using CsvHelper;
using System.Text;
using System.Net.Mail;

namespace LuXiu.Core;

/// <summary>组织和员工 Excel 与 CSV 导入。</summary>
public sealed class OrganizationImportService(Access access, OrganizationService orgs, UserService users, ImportCacheService cache,
    IErrorMessageLocalizer messages, ParameterService parameters, RuntimeSettingService settings, AccountLinkService links)
{
    private int Limit => settings.Number("excel.import.max_rows");
    private Store Store => access.Current;
    private static string ColumnKey(string header)
    {
        foreach (var suffix in new[] { "（必填）", " (required)" })
            if (header.EndsWith(suffix, StringComparison.Ordinal)) return header[..^suffix.Length];
        return header;
    }

    private static int ImportStatus(Dictionary<string, string> data)
    {
        var text = data["status"];
        if (text.Length == 0) throw new Fault(ErrorCodes.FieldRequired, ("field", "status"));
        if (!int.TryParse(text, out var status)) throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "status"));
        return Status(status);
    }

    private static string[] Headers(string kind) => kind switch
    {
        "users" => ["account", "realName", "orgCode", "posCode", "phone", "email", "employeeStatus", "employmentType", "status", "sortNo"],
        "orgs" => ["code", "name", "parentCode", "orgType", "sortNo", "remark", "status"],
        _ => throw new Fault(ErrorCodes.ImportKindInvalid)
    };

    private void Authorize(string kind) => access.Require(kind switch
    {
        "users" => "user.manage",
        "orgs" => "dept.manage",
        _ => throw new Fault(ErrorCodes.ImportKindInvalid)
    });

    /// <summary>生成带表头的导入模板。</summary>
    public FileContentResult Template(string kind, string format, bool english)
    {
        Authorize(kind);
        var headers = Headers(kind);
        for (int i = 0; i < headers.Length; i++)
            if (headers[i] is "posCode" or "orgType" or "sortNo" or "employeeStatus" or "employmentType" or "status") headers[i] += english ? " (required)" : "（必填）";
        return Workbooks.Export(format, kind, headers, []);
    }

    // 与模板导入的空行语义一致。仅忽略空白行，带引号的空值仍参与列数校验。
    private static bool ReadRecord(CsvReader csv)
    {
        while (csv.Read())
            if (csv.RawRecord.IndexOfAnyExcept((byte)' ', (byte)'\t') >= 0) return true;
        return false;
    }

    private List<ImportRow> Parse(IFormFile file, string kind)
    {
        FileService.Check(file, settings.Number("excel.import.max_upload_bytes"));
        if (file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return Workbooks.Import(file, Headers(kind), Limit, ColumnKey);
        if (!file.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) throw new Fault(ErrorCodes.ImportFormatInvalid);
        try
        {
            using var stream = file.OpenReadStream();
            // 只接受 UTF-8（可含 BOM），不自动探测其他编码或分隔符。
            using var reader = new StreamReader(stream, new UTF8Encoding(true, true), detectEncodingFromByteOrderMarks: false);
            using var csv = CsvReader.Create(reader, new CsvReaderOptions
            {
                HasHeader = false, Separator = ',', TrimWhitespace = true, TrackLineNumbers = true,
                IncludeValuesInExceptions = false, MalformedData = CsvMalformedDataHandling.Throw,
                FieldCountMismatch = CsvFieldCountHandling.Allow
            });
            var headers = Headers(kind);
            var limit = Limit;
            if (!ReadRecord(csv) || csv.FieldCount != headers.Length || !headers.SequenceEqual(csv.Current.ToArray().Select(ColumnKey)))
                throw new Fault(ErrorCodes.ImportFormatInvalid);
            List<ImportRow> rows = [];
            while (rows.Count <= limit && ReadRecord(csv))
            {
                // 缺列或多列按行报错，仍允许跳过错误行导入其他记录。
                var data = new Dictionary<string, string>();
                for (var i = 0; i < Math.Min(headers.Length, csv.FieldCount); i++)
                    data[headers[i]] = csv.GetString(i).Trim();
                rows.Add(new(checked((int)csv.LineNumber), "", csv.FieldCount == headers.Length, "", data));
            }
            if (rows.Count == 0 || rows.Count > limit) throw new Fault(ErrorCodes.ImportRowsInvalid, ("max", limit));
            return rows;
        }
        catch (Exception ex) when (ex is DecoderFallbackException or CsvFormatException)
        {
            throw new Fault(ErrorCodes.ImportFormatInvalid);
        }
    }

    private long ResolveOrg(string code, string action = "dept.manage")
    {
        if (code == "") return 0;
        return orgs.Visible(action).First(o => o.Code == code && o.Status == 1)?.Id
            ?? throw new Fault(ErrorCodes.ImportReferenceInvalid);
    }

    private static int ImportSort(Dictionary<string, string> data, bool english)
    {
        if (data["sortNo"].Length == 0)
            throw new Fault(ErrorCodes.FieldRequired, ("field", english ? "sort order (sortNo)" : "排序（sortNo）"));
        if (!int.TryParse(data["sortNo"], out var sort))
            throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "sortNo"));
        return sort;
    }

    private (User User, bool Changed) Employee(Dictionary<string, string> data, long id, bool english)
    {
        var org = ResolveOrg(data["orgCode"], "user.manage");
        var codes = data["posCode"].Split('|', StringSplitOptions.TrimEntries);
        if (codes[0].Length == 0) throw new Fault(ErrorCodes.FieldRequired, ("field", "posCode"));
        var positions = codes.Distinct(StringComparer.OrdinalIgnoreCase).Select(code => Store.Rows<Position>().First(p => p.Code == code && p.Status == 1)?.Id
            ?? throw new Fault(ErrorCodes.ImportReferenceInvalid)).ToArray();
        var pos = positions[0];
        var old = id == 0 ? null : users.Get(id, "user.manage");
        string email = data["email"];
        if (email != "" && (!MailAddress.TryCreate(email, out var mail) || mail.Address != email))
            throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "email"));
        if (data["phone"].Contains('*')) throw new Fault(ErrorCodes.UserPhoneInvalid);
        var row = users.Prepare(old?.Id, new UserInput(data["account"], data["realName"], old?.NickName,
            data["phone"], email, old?.Avatar, old?.Gender, org, pos, Required(data["employeeStatus"], field: "employeeStatus"),
            Required(data["employmentType"], field: "employmentType"), ImportStatus(data), PosIds: positions,
            JobNum: old?.JobNum, ManagerUserId: old?.ManagerUserId, JoinDate: old?.JoinDate, SortNo: ImportSort(data, english),
            Remark: old?.Remark, LanguageCode: old?.LanguageCode));
        return (row, old == null || old.SortNo != row.SortNo || !old.PosIds.ToHashSet().SetEquals(row.PosIds) || (old.RealName, old.OrgId, old.PosId, old.Phone, old.Email, old.EmployeeStatus, old.EmploymentType, old.Status) !=
            (row.RealName, row.OrgId, row.PosId, row.Phone, row.Email, row.EmployeeStatus, row.EmploymentType, row.Status));
    }

    private (Organization Org, bool Changed) Department(Dictionary<string, string> data, long id, long parent, bool planned, bool english)
    {
        var orgType = data["orgType"];
        if (orgType.Length == 0)
            throw new Fault(ErrorCodes.FieldRequired, ("field", english ? "organization type (orgType)" : "组织类型（orgType）"));
        var sort = ImportSort(data, english);
        var old = id == 0 ? null : orgs.Get(id, "dept.manage");
        var row = orgs.Prepare(old?.Id, new OrgInput(data["code"], data["name"], parent,
            orgType, sort, ImportStatus(data), data["remark"], LeaderName: old?.LeaderName, Phone: old?.Phone,
            Email: old?.Email, LeaderUserId: old?.LeaderUserId), planned);
        return (row, old == null || (old.Name, old.ParentId, old.OrgType, old.SortNo, old.Remark, old.Status) !=
            (row.Name, row.ParentId, row.OrgType, row.SortNo, row.Remark, row.Status));
    }

    private static string Action(long id, bool changed) => id == 0 ? "CREATE" : changed ? "UPDATE" : "UNCHANGED";

    /// <summary>解析文件并缓存逐行校验结果。</summary>
    public ImportPreview Preview(string kind, IFormFile file, string language, string? mode)
    {
        if (mode is not ("UPSERT" or "CREATE_ONLY")) throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "mode"));
        var email = kind == "users" && Limits().DeliveryMode == "EMAIL";
        Authorize(kind);
        var rows = Parse(file, kind);
        bool employees = kind == "users";
        var key = Headers(kind)[0];
        var byKey = rows.GroupBy(r => r.Data.GetValueOrDefault(key, ""), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var parents = new Dictionary<long, long>();
        if (!employees) parents = Store.Rows<Organization>().ToList().ToDictionary(o => o.Id, o => o.ParentId);
        var planned = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        if (!employees)
            foreach (var code in byKey.Keys.Where(c => c.Length is > 0 and <= 64))
                if (!Store.Rows<Organization>().Any(o => o.Code == code)) planned[code] = Yitter.IdGenerator.YitIdHelper.NextId();

        PlannedRow Invalid(ImportRow row, Fault fault) => new(row with
            { Valid = false, Action = "ERROR", Reason = messages.Localize(fault.Code, language, fault.Details) }, 0, 0, 0, 0);
        List<PlannedRow> plan = [];
        foreach (var row in rows)
        {
            try
            {
                if (!row.Valid) throw new Fault(ErrorCodes.ImportFormatInvalid);
                var code = Key(row.Data[key], key);
                if (byKey[code].Count != 1) throw new Fault(ErrorCodes.ImportDuplicate);
                if (employees)
                {
                    var id = Store.Rows<User>().First(u => u.Account == code)?.Id ?? 0;
                    if (mode == "CREATE_ONLY" && id != 0) throw new Fault(ErrorCodes.ImportDuplicate);
                    if (id == 0 && email && string.IsNullOrWhiteSpace(row.Data["email"])) throw new Fault(ErrorCodes.ProfileInvalid);
                    var (user, changed) = Employee(row.Data, id, RequestLanguage.IsEnglish(language));
                    plan.Add(new(row with { Action = Action(id, changed) }, id, user.Version, user.OrgId, user.PosId));
                }
                else
                {
                    var id = Store.Rows<Organization>().First(o => o.Code == code)?.Id ?? 0;
                    if (mode == "CREATE_ONLY" && id != 0) throw new Fault(ErrorCodes.ImportDuplicate);
                    bool pending = planned.TryGetValue(row.Data["parentCode"], out long parent);
                    if (!pending) parent = ResolveOrg(row.Data["parentCode"]);
                    var (org, changed) = Department(row.Data, id, parent, pending, RequestLanguage.IsEnglish(language));
                    if (pending) OrganizationRules.CheckChildType(byKey[row.Data["parentCode"]][0].Data["orgType"], org.OrgType);
                    var target = id == 0 ? planned[code] : id;
                    parents[target] = parent;
                    plan.Add(new(row with { Action = Action(id, changed) }, target, org.Version, parent, 0));
                }
            }
            catch (Fault fault) { plan.Add(Invalid(row, fault)); }
        }
        if (!employees)
        {
            for (int i = 0; i < plan.Count; i++)
            {
                var item = plan[i];
                if (!item.Row.Valid) continue;
                var seen = new HashSet<long>();
                for (var id = item.Id; id != 0; id = parents[id])
                {
                    if (seen.Add(id) && parents.ContainsKey(id)) continue;
                    plan[i] = Invalid(item.Row, new Fault(parents.ContainsKey(id) ? ErrorCodes.OrgParentCycle : ErrorCodes.ImportReferenceInvalid));
                    break;
                }
            }
        }
        var items = plan.Select(p => p.Row).ToList();
        int Count(string action) => items.Count(i => i.Action == action);
        return new(cache.Save(access, new(kind, mode, plan)), kind, new(items.Count, Count("CREATE"), Count("UPDATE"),
            Count("UNCHANGED"), Count("ERROR")), items);
    }

    /// <summary>消费预览标识并提交导入。</summary>
    public async Task<ImportResult> Commit(ImportCommit input, bool english, CancellationToken ct)
    {
        var plan = cache.Take(access, input.ImportToken, Authorize, input);
        var valid = plan.Rows.Where(p => p.Row.Valid).ToList();
        var failed = plan.Rows.Where(p => !p.Row.Valid).Select(p => p.Row).ToList();
        var passwords = new List<InitialPasswordItem>();
        int created = 0, updated = 0;
        var delivery = Limits().DeliveryMode;
        var mail = new List<User>();
        var result = Store.Atomic(() =>
        {
            var pending = valid.ToList();
            while (pending.Count > 0)
            {
                var before = pending.Count;
                foreach (var item in pending.ToArray())
                {
                    var data = item.Row.Data;
                    var create = item.Row.Action == "CREATE";
                    if (plan.Kind == "orgs" && pending.Any(p => p.Id == item.OrgId)) continue;
                    if (plan.Kind == "users")
                    {
                        var (user, changed) = Employee(data, item.Id, english);
                        if (user.Version != item.Version || user.OrgId != item.OrgId || user.PosId != item.PosId ||
                            Action(item.Id, changed) != item.Row.Action) throw new Fault(ErrorCodes.ImportChanged);
                        if (create)
                        {
                            var password = parameters.SetPassword(access.Current, user, null, true)!;
                            Store.Add(user);
                            users.WritePositions(user);
                            if (delivery == "EMAIL")
                            {
                                if (string.IsNullOrWhiteSpace(user.Email)) throw new Fault(ErrorCodes.ProfileInvalid);
                                mail.Add(user);
                            }
                            else passwords.Add(new(user.Account, password));
                        }
                        else if (changed)
                        {
                            Store.Save(user, item.Version);
                            users.RemovePrimaryLink(user);
                            users.WritePositions(user);
                        }
                    }
                    else
                    {
                        if (ResolveOrg(data["parentCode"]) != item.OrgId) throw new Fault(ErrorCodes.ImportChanged);
                        var id = create ? 0 : item.Id;
                        var (org, changed) = Department(data, id, item.OrgId, false, english);
                        if (org.Version != item.Version || Action(id, changed) != item.Row.Action)
                            throw new Fault(ErrorCodes.ImportChanged);
                        if (create)
                        {
                            org.Id = item.Id;
                            Store.Add(org);
                        }
                        else if (changed) Store.Save(org, item.Version);
                    }
                    if (create) created++;
                    else if (item.Row.Action == "UPDATE") updated++;
                    pending.Remove(item);
                }
                if (pending.Count == before) throw new Fault(ErrorCodes.OrgParentCycle);
            }
            return new ImportResult(created, updated, plan.Rows.Count - created - updated, failed, passwords);
        });
        var failures = new List<string>();
        foreach (var user in mail)
        {
            try { await links.Send(Store, user, user.Email, true, english, ct, temporary: true); }
            catch (Fault e) when (e.Code == ErrorCodes.MailUnavailable) { failures.Add(user.Account); }
        }
        return result with { DeliveryMode = delivery, DeliveryFailures = failures.ToArray() };
    }
    internal ImportLimits Limits() => new(Limit, settings.Number("excel.import.max_upload_bytes"), parameters.Policy("auth.credential_delivery"));

    internal FileContentResult Receipt(ImportReceipt input, string format)
    {
        var plan = cache.Take(access, input.ImportToken, Authorize);
        var columns = Headers(plan.Kind);
        return Workbooks.Export(format, "import-errors", ["rowNo", "reason", .. columns],
            plan.Rows.Where(x => !x.Row.Valid).Select(x => new object?[] { x.Row.RowNo, x.Row.Reason }
                .Concat(columns.Select(k => k is "phone" or "email" ? "******" : x.Row.Data.GetValueOrDefault(k))).ToArray()));
    }
}

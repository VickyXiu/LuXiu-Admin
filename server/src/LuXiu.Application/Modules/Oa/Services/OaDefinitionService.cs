namespace LuXiu.Application;

/// <summary>流程草稿与不可变发布版本。</summary>
public sealed class OaDefinitionService(Access access, OaCandidateService candidates, OaWebhookService hooks, DictionaryService dictionaries)
{
    private Store Db => access.Current;

    internal Page<OaDefinition> List(Query q, string? category)
    {
        q.SortOrder ??= "desc";
        return q.Read(Db.Rows<OaDefinition>().IgnoreColumns(d => d.NodesJson)
            .WhereIF(q.Status.HasValue, d => d.Status == q.Status)
            .WhereIF(!string.IsNullOrEmpty(category), d => d.Category == category)
            .WhereIF(q.Text.Length > 0, d => d.Code.Contains(q.Text) || d.Name.Contains(q.Text)));
    }

    internal OaDefinitionDetail Detail(long id)
    {
        var row = Db.Get<OaDefinition>(id);
        return new(row, OaFlowService.Read<OaNodeInput[]>(row.NodesJson), hooks.Info(Db, row));
    }

    internal OaDefinition Save(long? id, OaDefinitionInput input) => Db.Atomic(() =>
    {
        var row = id.HasValue ? Db.Get<OaDefinition>(id.Value) : new OaDefinition();
        row.Code = Key(input.Code);
        row.Name = Required(input.Name, 100);
        row.Category = Required(input.Category);
        OaFlowService.ValidateCategory(Db, row.Category);
        var code = row.Code;
        var current = row.Id;
        if (Db.Rows<OaDefinition>().Any(d => d.Code == code && d.Id != current)) throw Fault.Duplicate();
        OaBindingService.Configure(Db, row, input);
        if (row.Id == 0) row.Id = Yitter.IdGenerator.YitIdHelper.NextId();
        if (input.WebhookSpecified) row.WebhookCipher = hooks.Protect(Db, row, input.Webhook);
        row.PrintTemplateId = input.PrintTemplateId is long tid ? Db.Get<PrintTemplate>(tid).Id : null;
        row.Status = Status(input.Status);
        row.Remark = Optional(input.Remark, 500);
        row.NodesJson = OaFlowService.Write(input.Nodes);
        if (input.Nodes == null || row.NodesJson.Length > 1_000_000) throw OaFlowService.Invalid();
        return id.HasValue ? Db.Save(row, Present(input.Version)) : Db.Add(row);
    });

    internal OaDefinition SetStatus(long id, OaStatusInput input)
    {
        var row = Db.Get<OaDefinition>(id);
        row.Status = Status(input.Status);
        return Db.Save(row, Present(input.Version));
    }

    // 发起、发布和删除先锁定同一租户的同一行。避免删除检查与发起插入交错。
    internal static OaDefinition Lock(Store db, long id)
    {
        var tenant = db.Owner;
        db.Db.Updateable<OaDefinition>().SetColumns(d => d.Version == d.Version)
            .Where(d => d.Id == id && d.TenantId == tenant && !d.IsDeleted).ExecuteCommand();
        return db.Get<OaDefinition>(id);
    }

    internal bool Delete(long id, int? version) => Db.Atomic(() =>
    {
        var row = Lock(Db, id);
        if (row.Version != Present(version)) throw Fault.Conflict();
        if (Db.Rows<OaInstance>().Any(i => i.DefinitionId == id && (i.Status == "RUNNING" || i.Status == "RETURNED")))
            throw new Fault(ErrorCodes.OaDefinitionInUse);
        row.Code = "deleted-" + id;
        Db.Remove(row);
        return true;
    });

    private static FormSchema PublishedForm(Store db, long formId)
    {
        var form = db.Rows<FormSchema>().First(f => f.Id == formId && f.Status == 1 && f.PublishedVersion > 0);
        return form?.PublishedSchemaJson != null ? form : throw new Fault(ErrorCodes.OaFormInvalid);
    }

    private long? PrintSnapshot(long? id, long definitionId)
    {
        if (!id.HasValue) return null;
        var template = Db.Rows<PrintTemplate>().First(t => t.Id == id && t.Status == 1 && t.RetiredAt == null);
        if (template == null || template.PublishedVersion <= 0) throw new Fault(ErrorCodes.OaPrintInvalid);
        var number = template.PublishedVersion;
        var snapshot = Db.Rows<PrintTemplateVersion>().First(v => v.TemplateId == id && v.VersionNo == number);
        if (snapshot?.PageJson == null || snapshot.Binding is { } binding &&
            (binding.Type != "oa" || binding.DefinitionId != null && binding.DefinitionId != definitionId))
            throw new Fault(ErrorCodes.OaPrintInvalid);
        return snapshot.Id;
    }

    internal OaVersion Publish(long id, OaActionInput input) => Db.Atomic(() =>
    {
        var row = Lock(Db, id);
        if (row.Version != Present(input.Version)) throw Fault.Conflict();
        OaFlowService.ValidateCategory(Db, row.Category);
        var schema = row.FormId is long formId ? PublishedForm(Db, formId) : null;
        var form = row.BindingMode == "CUSTOM_ROUTE" ? OaFormService.Custom() : new OaFormService(schema?.PublishedSchemaJson);
        var nodes = OaFlowService.Read<OaNodeInput[]>(row.NodesJson);
        OaFlowService.Validate(Db, candidates, nodes, form);
        var children = OaBindingService.Pin(Db, row, nodes, form);
        var version = Db.Add(new OaVersion
        {
            DefinitionId = row.Id, VersionNo = row.PublishedVersion + 1, Code = row.Code, Name = row.Name,
            Category = row.Category, NodesJson = row.NodesJson, FormId = row.FormId,
            FormJson = schema?.PublishedSchemaJson ?? "[]", FormVersion = schema?.PublishedVersion,
            BindingMode = row.BindingMode, BusinessType = row.BusinessType, DetailRoute = row.DetailRoute,
            ChildrenJson = children.Count > 0 ? OaFlowService.Write(children) : null, WebhookCipher = row.WebhookCipher,
            PrintTemplateVersionId = PrintSnapshot(row.PrintTemplateId, row.Id)
        });
        Db.AddRange(OaFlowService.Index(nodes, version.Id));
        row.PublishedVersion = version.VersionNo;
        Db.Save(row, input.Version);
        return version;
    });

    internal Page<OaVersion> Versions(long id, Query q)
    {
        q.SortOrder ??= "desc";
        return q.Read(Db.Rows<OaVersion>().IgnoreColumns(v => new { v.FormJson, v.NodesJson })
            .Where(v => v.DefinitionId == id), "versionNo");
    }

    internal OaVersionDetail Version(long id, int number)
    {
        var version = Db.Rows<OaVersion>().First(v => v.DefinitionId == id && v.VersionNo == number) ?? throw Fault.Missing();
        // 名称随打印版本冻结，不受当前模板改名或重新发布影响。
        var page = version.PrintTemplateVersionId is long printId
            ? Db.Rows<PrintTemplateVersion>().Where(v => v.Id == printId).Select(v => v.PageJson).First()
            : null;
        var printTemplateName = page == null ? null : JsonSerializer.Deserialize<PrintPage>(page)?.Name;
        return new(version, OaFlowService.Read<OaNodeInput[]>(version.NodesJson), OaFlowService.Read<JsonElement[]>(version.FormJson),
            printTemplateName);
    }

    internal Page<OaVersion> Available(Query q, string? category)
    {
        // 草稿名称、分类、流程图和表单均不参与发起页查询。
        var tenant = Db.Owner;
        return q.Read(Db.Rows<OaVersion>().IgnoreColumns(v => new { v.FormJson, v.NodesJson })
            .Where(v => SqlFunc.Subqueryable<OaDefinition>().Where(d => d.TenantId == tenant && !d.IsDeleted &&
                d.Status == 1 && d.Id == v.DefinitionId && d.PublishedVersion == v.VersionNo).Any())
            .WhereIF(!string.IsNullOrEmpty(category), v => v.Category == category)
            .WhereIF(q.Text.Length > 0, v => v.Code.Contains(q.Text) || v.Name.Contains(q.Text)), "name");
    }

    internal static OaVersion Active(Store db, OaDefinition row)
    {
        if (row.Status != 1 || row.PublishedVersion == 0) throw new Fault(ErrorCodes.OaDefinitionUnavailable);
        var id = row.Id;
        var number = row.PublishedVersion;
        return db.Rows<OaVersion>().First(v => v.DefinitionId == id && v.VersionNo == number)
            ?? throw new Fault(ErrorCodes.OaDefinitionUnavailable);
    }

    internal OaStartForm StartForm(long id)
    {
        var version = Active(Db, Db.Get<OaDefinition>(id));
        var nodes = OaFlowService.Read<OaNodeInput[]>(version.NodesJson);
        var permissions = OaFormService.Permissions(nodes[0], true);
        return new(version, OaFormService.Frozen(version).Visible(permissions), permissions, OaFlowService.Selections(nodes));
    }

    internal JsonElement[] Fields(long id) => OaFlowService.Read<JsonElement[]>(PublishedForm(Db, id).PublishedSchemaJson!);

    internal OaDictionaryOption[] DictionaryOptions(string language)
    {
        return dictionaries.EnabledTypes(language).Select(t => new OaDictionaryOption(t.Code, t.Name)).ToArray();
    }

    internal Page<OaOption> Options(Query q, string kind)
    {
        Page<OaOption> Map<T>(ISugarQueryable<T> query, Func<T, OaOption> project) where T : class, new()
        {
            var page = q.Read(query);
            return new(page.Items.Select(project).ToList(), page.Total, page.PageNumber, page.PageSize);
        }
        var forMonitor = kind is "APPROVER" or "PROCESS" && access.Permissions.Contains("oa.monitor");
        var forParticipant = kind is "USER" or "APPROVER" or "CC" &&
            access.Permissions.Overlaps(["oa.start", "oa.task.view", "oa.delegate.manage"]);
        if (!forMonitor && !forParticipant) access.Require("oa.definition.manage");
        return kind switch
        {
            "USER" or "APPROVER" or "CC" => Map((kind == "USER"
                    ? Db.Rows<User>().Where(x => x.Status == 1) : candidates.Users(kind == "CC"))
                .WhereIF(q.Text.Length > 0, x => x.RealName.Contains(q.Text) || x.Account.Contains(q.Text)),
                x => new(x.Id, x.RealName, x.Account)),
            "ROLE" => Map(Db.Rows<Role>().Where(x => x.Status == 1)
                .WhereIF(q.Text.Length > 0, x => x.Name.Contains(q.Text) || x.Code.Contains(q.Text)), x => new(x.Id, x.Name, x.Code)),
            "POSITION" => Map(Db.Rows<Position>().Where(x => x.Status == 1)
                .WhereIF(q.Text.Length > 0, x => x.Name.Contains(q.Text) || x.Code.Contains(q.Text)), x => new(x.Id, x.Name, x.Code)),
            "ORG" => Map(Db.Rows<Organization>().Where(x => x.Status == 1)
                .WhereIF(q.Text.Length > 0, x => x.Name.Contains(q.Text) || x.Code.Contains(q.Text)), x => new(x.Id, x.Name, x.Code)),
            "PROCESS" => Map(Db.Rows<OaDefinition>().Where(x => x.PublishedVersion > 0)
                .WhereIF(!forMonitor, x => x.Status == 1)
                .WhereIF(q.Status.HasValue, x => x.Status == q.Status)
                .WhereIF(q.Text.Length > 0, x => x.Name.Contains(q.Text) || x.Code.Contains(q.Text)), x => new(x.Id, x.Name, x.Code)),
            "FORM" => Map(Db.Rows<FormSchema>().Where(x => x.Status == 1 && x.PublishedVersion > 0 && x.PublishedSchemaJson != null)
                .WhereIF(q.Text.Length > 0, x => x.Name.Contains(q.Text) || x.Code.Contains(q.Text)), x => new(x.Id, x.Name, x.Code)),
            "PRINT" => Map(Db.Rows<PrintTemplate>().Where(x => x.Status == 1 && x.PublishedVersion > 0 && x.RetiredAt == null)
                .WhereIF(q.Text.Length > 0, x => x.Name.Contains(q.Text) || x.Code.Contains(q.Text)), x => new(x.Id, x.Name, x.Code)),
            _ => throw OaFlowService.Invalid()
        };
    }

    internal OaDefinitionInput Export(long id)
    {
        var row = Db.Get<OaDefinition>(id);
        return new(row.Code, row.Name, row.Category, row.FormId, row.PrintTemplateId, row.Status,
            OaFlowService.Read<OaNodeInput[]>(row.NodesJson), row.Remark, null, row.BindingMode!, row.BusinessType,
            row.DetailRoute);
    }

    internal OaDefinition Import(OaDefinitionInput input) => Db.Atomic(() =>
    {
        if (input.Webhook != null || input.Version.HasValue) throw new Fault(ErrorCodes.OaTransferInvalid);
        var draft = Save(null, input);
        var form = draft.FormId is long formId ? new OaFormService(PublishedForm(Db, formId).PublishedSchemaJson) : OaFormService.Custom();
        OaFlowService.Validate(Db, candidates, input.Nodes, form);
        OaBindingService.Pin(Db, draft, input.Nodes, form);
        PrintSnapshot(draft.PrintTemplateId, draft.Id);
        return draft;
    });

    internal OaDefinition Clone(long id, OaCloneInput input) => Db.Atomic(() =>
    {
        var original = Lock(Db, id);
        if (original.Version != Present(input.Version)) throw Fault.Conflict();
        var draft = Export(id);
        // 仅绑定原定义的打印模板不能自动授权给新定义。
        if (draft.PrintTemplateId is long tid && Db.Get<PrintTemplate>(tid).Binding?.DefinitionId != null)
            throw new Fault(ErrorCodes.OaPrintInvalid);
        return Save(null, draft with { Code = input.Code, Name = input.Name, Status = input.Status });
    });

    internal Page<OaDelivery> Deliveries(long id, Query q, long? instanceId, string? state)
    {
        q.SortOrder ??= "desc";
        // 删除定义后保留该租户的投递审计，但不能借此探测外租户定义。
        if (!Db.Rows<OaDefinition>().Any(d => d.Id == id) && !Db.Rows<OaDelivery>().Any(d => d.DefinitionId == id))
            throw Fault.Missing();
        return q.Read(Db.Rows<OaDelivery>().IgnoreColumns(x => x.Payload).Where(x => x.DefinitionId == id)
            .WhereIF(instanceId.HasValue, x => x.InstanceId == instanceId)
            .WhereIF(!string.IsNullOrEmpty(state), x => x.Status == state));
    }
}

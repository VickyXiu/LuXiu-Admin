namespace LuXiu.Application;

/// <summary>公告审批、发布和回执服务。</summary>
public sealed class NoticeService(Access access, DictionaryService dictionaries, TimeProvider clock, IEventPublisher events, InboxService inbox, ParameterService settings, LanguageService languages, FileService tenantFiles)
{
    private Store Store => access.Current;
    private NoticeAudienceService Audience => new(Store, settings.Policy("notice.audience_children") == "1");
    private Func<Notice, bool>? reader;
    /// <summary>判断本人是否为有效受众。</summary>
    public bool CanRead(Notice n) => (reader ??= Audience.Reader(access.User))(n);
    private bool Has(string permission) => access.Permissions.Contains("notice." + permission);
    /// <summary>查询受众选项。</summary>
    public AudienceOptions Options() => Audience.Options();

    // 管理列表和打印记录选择必须按相同的组织及本人范围过滤，再执行分页。
    internal ISugarQueryable<Notice> ManagedRows()
    {
        var rows = Store.Rows<Notice>();
        if (access.VisibleOrgs("notice.view") is not { } range) return rows;
        var orgs = range.ToArray();
        var owner = access.IncludesSelf("notice.view") ? access.User.Id : -1;
        return rows.Where(n => orgs.Contains(n.OrgId) || n.CreatedBy == owner);
    }

    /// <summary>按管理或个人视角查询公告。</summary>
    public Page<Notice> List(Query query, bool mine, string? status, string? noticeType, string? priority)
    {
        var text = query.Text;
        var rows = (mine ? Store.Rows<Notice>().Where(n => n.Status == "PUBLISHED") : ManagedRows())
            .WhereIF(!string.IsNullOrEmpty(status), n => n.Status == status)
            .WhereIF(!string.IsNullOrEmpty(noticeType), n => n.NoticeType == noticeType)
            .WhereIF(!string.IsNullOrEmpty(priority), n => n.Priority == priority)
            .WhereIF(text != "", n => n.Title.Contains(text) || n.Content.Contains(text));
        query.SortOrder ??= "desc";
        if (mine)
        {
            var ids = rows.Clone().Select(n => new Notice { Id = n.Id, Status = n.Status,
                RecipientSnapshot = n.RecipientSnapshot, AudienceType = n.AudienceType, AudienceJson = n.AudienceJson }).ToList().Where(CanRead).Select(n => n.Id).ToArray();
            rows = rows.Where(n => ids.Contains(n.Id));
        }
        var page = query.Read(rows, mine ? "publishedAt" : "updatedAt");
        Decorate(page.Items);
        return page;
    }

    private readonly Dictionary<string, (HashSet<long>? Range, bool Self)> scopes = [];

    internal bool InRange(Notice n, string permission)
    {
        if (!Has(permission)) return false;
        var action = "notice." + permission;
        if (!scopes.TryGetValue(action, out var scope))
            scopes[action] = scope = (access.VisibleOrgs(action), access.IncludesSelf(action));
        return scope.Range == null || scope.Range.Contains(n.OrgId) || scope.Self && n.CreatedBy == access.User.Id;
    }

    private IEnumerable<string> Actions(Notice n) => NoticeFlow.Actions(n, p => InRange(n, p), CanRead);

    private void Decorate(List<Notice> rows)
    {
        if (rows.Count == 0) return;
        var ids = rows.Select(n => n.Id).ToArray();
        var files = rows.SelectMany(n => n.AttachmentFileIds ?? []).Distinct().ToArray();
        var previewTypes = FilePreviewService.Allowed(settings);
        var attachments = Store.Rows<FileObject>().Where(f => files.Contains(f.Id) && f.TrashedAt == null && f.BizType != "AVATAR")
            .ToList().ToDictionary(f => f.Id, f => new NoticeAttachment(f.Id, f.OriginalName, f.SizeBytes, f.ContentType) { CanPreview = f.PreviewType != null && previewTypes.Contains(f.PreviewType) });
        var reads = Store.Rows<NoticeRead>().Where(r => ids.Contains(r.NoticeId)).ToList().ToLookup(r => r.NoticeId);
        var receipts = Store.Rows<NoticeReceipt>().Where(r => ids.Contains(r.NoticeId));
        var counts = receipts.Clone().GroupBy(r => r.NoticeId)
            .Select(r => new { r.NoticeId, Count = SqlFunc.AggregateCount(r.Id) }).ToList().ToDictionary(r => r.NoticeId, r => r.Count);
        var mine = receipts.Where(r => r.UserId == access.User.Id).ToList().ToDictionary(r => r.NoticeId);
        foreach (var row in rows)
        {
            row.AttachmentFileIds ??= [];
            row.Attachments = row.AttachmentFileIds.Where(attachments.ContainsKey).Select((id, i) => attachments[id] with { SortNo = i + 1 }).ToArray();
            row.ReadAt = reads[row.Id].FirstOrDefault(x => x.UserId == access.User.Id)?.CreatedAt;
            row.Read = row.ReadAt.HasValue;
            row.ConfirmedAt = mine.GetValueOrDefault(row.Id)?.ConfirmedAt;
            row.ConfirmedCount = counts.GetValueOrDefault(row.Id);
            row.AvailableActions = Actions(row).ToList();
        }
    }

    /// <summary>获取公告并按配置处理自动回执。</summary>
    public Notice Detail(long id, bool confirm = false, bool mineOnly = false)
    {
        var row = Store.Get<Notice>(id);
        var eligible = CanRead(row);
        if (!eligible && (mineOnly || !Has("view"))) throw Fault.Missing();
        if (!eligible) access.CheckRow("notice.view", row.OrgId, row.CreatedBy);
        if (confirm && (!eligible || row.ReceiptMode != "MANUAL")) throw new Fault(ErrorCodes.NoticeStateInvalid);
        if (eligible) RecordRead(row, confirm || row.ReceiptMode == "AUTO");
        Decorate([row]);
        return row;
    }

    private void RecordRead(Notice row, bool confirm)
    {
        var user = access.User;
        if (Store.Rows<NoticeRead>().Any(r => r.NoticeId == row.Id && r.UserId == user.Id) &&
            (!confirm || Store.Rows<NoticeReceipt>().Any(r => r.NoticeId == row.Id && r.UserId == user.Id))) return;
        Store.Atomic(() =>
        {
            // Serialize first confirmations with withdrawal without changing the editorial version.
            Store.Db.Updateable<Notice>().SetColumns(n => n.Version == n.Version)
                .Where(n => n.TenantId == Store.TenantId && n.Id == row.Id && !n.IsDeleted).ExecuteCommand();
            var latest = Store.Get<Notice>(row.Id);
            if (latest.Status != "PUBLISHED" || latest.ContentVersion != row.ContentVersion) throw Fault.Conflict();
            if (!Store.Rows<NoticeRead>().Any(r => r.NoticeId == row.Id && r.UserId == user.Id))
                Store.Add(new NoticeRead { NoticeId = row.Id, UserId = user.Id });
            if (!confirm || Store.Rows<NoticeReceipt>().Any(r => r.NoticeId == row.Id && r.UserId == user.Id)) return false;
            Store.Add(new NoticeReceipt { NoticeId = row.Id, UserId = user.Id, UserName = user.RealName,
                OrgName = Store.Rows<Organization>().First(o => o.Id == user.OrgId)?.Name ?? "",
                ConfirmedAt = clock.GetUtcNow().UtcDateTime, ContentVersion = row.ContentVersion, ReceiptMode = row.ReceiptMode });
            inbox.Close(Store, row.Id, user.Id);
            return true;
        });
    }

    /// <summary>分页统计回执和接收人数。</summary>
    public ReceiptPage Receipts(long id, Query query)
    {
        var row = Store.Get<Notice>(id);
        access.CheckRow("notice.receipts.view", row.OrgId, row.CreatedBy);
        var text = query.Text;
        var all = Store.Rows<NoticeReceipt>().Where(r => r.NoticeId == id);
        int confirmed = all.Clone().Count();
        var page = query.Read(all.WhereIF(text != "", r => r.UserName.Contains(text) || r.OrgName.Contains(text)), "confirmedAt");
        return new(page.Items, page.Total, page.PageNumber, page.PageSize, confirmed, row.ExpectedReceiptCount);
    }

    private static Fault Invalid(string field) => new(ErrorCodes.NoticeOptionInvalid, ("field", field));

    /// <summary>保存草稿并处理内容变更后的审批。</summary>
    public Notice Save(long? id, NoticeInput input, bool preview = false)
    {
        var row = id.HasValue ? Store.Get<Notice>(id.Value) : new Notice { OrgId = access.User.OrgId };
        if (!id.HasValue) access.CheckRow("notice.create", access.User.OrgId, access.User.Id);
        if (id.HasValue) access.CheckRow("notice.edit", row.OrgId, row.CreatedBy);
        if (id.HasValue)
        {
            NoticeFlow.Ensure(row, input.Version, input.ContentVersion, false);
            if (!Actions(row).Contains("edit")) throw new Fault(ErrorCodes.NoticeStateInvalid);
        }
        var before = NoticeFlow.Revision(row);
        var dicts = dictionaries.All(false);
        row.Title = Required(input.Title, 200);
        var format = NoticeContentService.Format(id.HasValue
            ? input.ContentFormat ?? row.ContentFormat
            : settings.Policy("notice.content_format"));
        if (row.ContentFormat != format) row.LocalizedContent = null;
        row.ContentFormat = format;
        row.Content = NoticeContentService.Validate(format, input.Content);
        row.NoticeType = dicts["notice_type"].Any(i => i.Value == input.NoticeType) ? Required(input.NoticeType) : throw Invalid("noticeType");
        row.Priority = dicts["notice_priority"].Any(i => i.Value == input.Priority) ? Required(input.Priority) : throw Invalid("priority");
        row.PublishMode = settings.Policy("notice.publish_mode");
        row.ReceiptMode = settings.Policy("notice.receipt_mode");
        if (row.PublishMode is not ("DIRECT" or "APPROVAL")) throw Invalid("publishMode");
        if (row.ReceiptMode is not ("NONE" or "MANUAL" or "AUTO")) throw Invalid("receiptMode");
        row.AudienceType = Required(input.AudienceType);
        row.AudienceIds = Audience.Validate(row.AudienceType, input.AudienceIds);
        row.Remark = Optional(input.Remark, 500);
        var previous = row.AttachmentFileIds ?? [];
        row.AttachmentFileIds = input.AttachmentFileIds?.Distinct().ToArray() ?? previous;
        if (row.AttachmentFileIds.Length > 200) throw Invalid("attachmentFileIds");
        void ValidateFiles()
        {
            var source = settings.Policy("notice.attachment_source");
            foreach (var fid in row.AttachmentFileIds.Except(previous)) tenantFiles.CheckAttachment(fid, source);
        }
        if (preview)
        {
            ValidateFiles();
            Decorate([row]);
            return row;
        }
        var changed = !before.Equals(NoticeFlow.Revision(row));
        if (id.HasValue && changed)
        {
            NoticeFlow.Revise(row);
        }
        Store.Atomic(() =>
        {
            var fileIds = row.AttachmentFileIds;
            if (fileIds.Length > 0)
            {
                FileService.LockFiles(Store, fileIds);
                ValidateFiles();
                if (Store.Rows<FileObject>().Count(f => fileIds.Contains(f.Id) && f.TrashedAt == null && f.BizType != "AVATAR") != fileIds.Length)
                    throw Fault.Missing();
            }
            if (id == null) Store.Add(row);
            else Store.Save(row, input.Version);
            if (changed)
            {
                if (id.HasValue) inbox.Close(Store, row.Id);
                if (row.PublishMode == "APPROVAL") NotifyHandlers(row, "notice.approve", "NOTICE_APPROVAL");
            }
            return true;
        });
        Decorate([row]);
        return row;
    }

    private void NotifyHandlers(Notice row, string permission, string kind) =>
        inbox.Deliver(Store, row, kind, Audience.Handlers(access.Available, permission, row));

    /// <summary>删除草稿。</summary>
    public void Delete(long id)
    {
        var row = Store.Get<Notice>(id);
        access.CheckRow("notice.edit", row.OrgId, row.CreatedBy);
        if (row.Status != "DRAFT") throw new Fault(ErrorCodes.NoticeStateInvalid);
        Store.Atomic(() =>
        {
            Store.Remove(row);
            inbox.Close(Store, row.Id);
            return true;
        });
    }

    /// <summary>校验版本并执行公告状态变更。</summary>
    public Notice Act(long id, string action, int? version, int? contentVersion = null, DateTime? scheduledAt = null)
    {
        var row = Store.Get<Notice>(id);
        access.CheckRow(action is "approve" or "withdraw" ? "notice." + action : "notice.publish", row.OrgId, row.CreatedBy);
        NoticeFlow.Ensure(row, version, contentVersion, action is "approve" or "publish" or "schedule");
        if (!Actions(row).Contains(action)) throw new Fault(ErrorCodes.NoticeStateInvalid);
        var now = clock.GetUtcNow().UtcDateTime;
        if (action == "publish")
        {
            var targets = Audience.Recipients(row);
            if (row.AudienceType == "ORG" && settings.Policy("notice.audience_mode") == "SNAPSHOT") row.RecipientSnapshot = targets;
            Publish(Store, row, targets, now, events, inbox);
        }
        else Store.Atomic(() =>
        {
            NoticeFlow.Transition(row, action, access.User, now, scheduledAt);
            Store.Save(row, version);
            if (action == "withdraw") events.Publish(Store, new NoticeDistribution(id, row.ContentVersion, true, []));
            else inbox.Close(Store, id);
            if (row.Status == "APPROVED") NotifyHandlers(row, "notice.publish", "NOTICE_PUBLISH");
            return true;
        });
        Decorate([row]);
        return row;
    }

    internal static void Publish(Store store, Notice row, long[] audience, DateTime now, IEventPublisher events, InboxService inbox) => store.Atomic(() =>
    {
        NoticeFlow.Publish(row, audience.Length, now);
        store.Save(row, row.Version);
        inbox.Close(store, row.Id);
        events.Publish(store, new NoticeDistribution(row.Id, row.ContentVersion, false, audience));
        return true;
    });
    internal static NoticeTranslation[] ReadTranslations(Notice row) =>
        JsonSerializer.Deserialize<NoticeTranslation[]>(row.LocalizedContent ?? "[]")!;
    internal static Notice Translate(Notice row, string language)
    {
        var translation = ReadTranslations(row).FirstOrDefault(x => x.LangCode == language);
        row.Title = translation?.Title ?? row.Title;
        row.Content = translation?.Content ?? row.Content;
        return row;
    }
    internal NoticeLanguages Content(long id, NoticeTranslationBatch? batch)
    {
        var row = Store.Get<Notice>(id);
        access.CheckRow("notice.edit", row.OrgId, row.CreatedBy);
        var values = ReadTranslations(row).ToDictionary(t => t.LangCode);
        if (batch != null)
        {
            NoticeFlow.Ensure(row, batch.Version, batch.ContentVersion, true);
            if (!Actions(row).Contains("edit")) throw new Fault(ErrorCodes.NoticeStateInvalid);
            var allowed = languages.Available(access.Tenant).Select(l => l.Code).ToHashSet();
            foreach (var t in batch.Translations)
            {
                if (t == null || !allowed.Remove(t.LangCode)) throw new Fault(ErrorCodes.TranslationInvalid);
                string? title = string.IsNullOrWhiteSpace(t.Title) ? null : Required(t.Title, 200);
                string? body = string.IsNullOrWhiteSpace(t.Content) ? null : NoticeContentService.Validate(row.ContentFormat, t.Content);
                if (title == null && body == null) values.Remove(t.LangCode);
                else values[t.LangCode] = new(t.LangCode, title, body);
            }
            var result = JsonSerializer.Serialize(values.Values.OrderBy(t => t.LangCode, StringComparer.Ordinal));
            if (result != (row.LocalizedContent ?? "[]")) Store.Atomic(() =>
            {
                row.LocalizedContent = result;
                NoticeFlow.Revise(row);
                Store.Save(row, batch.Version);
                inbox.Close(Store, id);
                if (row.PublishMode == "APPROVAL") NotifyHandlers(row, "notice.approve", "NOTICE_APPROVAL");
                return true;
            });
        }
        return new(row.Title, row.Content, row.Version, row.ContentVersion, values.Values.ToArray());
    }

    /// <summary>新建公告的生效默认值。</summary>
    public NoticeDefaults Defaults() => new(settings.Policy("notice.publish_mode"),
        NoticeContentService.Format(settings.Policy("notice.content_format")), settings.Policy("notice.receipt_mode"), settings.Policy("notice.attachment_source"));

    /// <summary>在当前企业的同一事务内修改三项默认策略。</summary>
    public NoticeDefaults Configure(NoticeDefaultsInput input)
    {
        var format = NoticeContentService.Format(input.ContentFormat);
        Store.Atomic(() =>
        {
            settings.Override("notice.publish_mode", new(input.PublishMode));
            settings.Override("notice.content_format", new(format));
            settings.Override("notice.receipt_mode", new(input.ReceiptMode));
            return true;
        });
        return Defaults();
    }

    /// <summary>管理详情不产生阅读或确认记录。</summary>
    public Notice Managed(long id)
    {
        var row = Store.Get<Notice>(id);
        if (!InRange(row, "view")) throw Fault.Denied();
        Decorate([row]);
        if (row.Status == "PUBLISHED")
        {
            var reads = Store.Rows<NoticeRead>().Where(x => x.NoticeId == id).Select(x => x.UserId).ToList().ToHashSet();
            row.ReadCount = reads.Count;
            row.UnreadCount = Audience.Current(row).Count(uid => !reads.Contains(uid));
        }
        return row;
    }

    /// <summary>按实际发布的受众规则预演，不触发审批或投递。</summary>
    public PublishPreview Preview(long id)
    {
        var row = Store.Get<Notice>(id);
        if (!InRange(row, "publish")) throw Fault.Denied();
        if (row.Status is not ("DRAFT" or "RECONFIRM" or "APPROVED" or "SCHEDULED")) throw new Fault(ErrorCodes.NoticeStateInvalid);
        Decorate([row]);
        return Audience.Preview(row);
    }

    /// <summary>只统计当前用户仍可接收的公告，阅读与待确认分开计算。</summary>
    public NoticeUnread Unread()
    {
        var uid = access.User.Id;
        var read = Store.Rows<NoticeRead>().Where(r => r.UserId == uid).Select(r => r.NoticeId).ToList().ToHashSet();
        var confirmed = Store.Rows<NoticeReceipt>().Where(r => r.UserId == uid).Select(r => r.NoticeId).ToList().ToHashSet();
        var rows = Store.Rows<Notice>().Where(n => n.Status == "PUBLISHED").Select(n => new Notice {
            Id = n.Id, Status = n.Status, ReceiptMode = n.ReceiptMode, AudienceJson = n.AudienceJson,
            AudienceType = n.AudienceType, RecipientSnapshot = n.RecipientSnapshot }).ToList().Where(CanRead).ToList();
        return new(rows.Count(r => !read.Contains(r.Id)), rows.Count(r => r.ReceiptMode != "NONE" && !confirmed.Contains(r.Id)));
    }

    /// <summary>公告附件只允许有范围的管理者或当前有效受众访问。</summary>
    public Task<(Stream Stream, string Name)> Attachment(long id, long fileId, CancellationToken token, bool seek = false)
    {
        var row = Store.Get<Notice>(id);
        if (row.AttachmentFileIds?.Contains(fileId) != true || (Store.Actor.ActorType == ActorTypes.OpenApi || !CanRead(row)) && !InRange(row, "view")) throw Fault.Missing();
        var file = Store.Get<FileObject>(fileId);
        if (file.BizType == "AVATAR" || file.TrashedAt != null) throw Fault.Missing();
        return tenantFiles.Open(Store, file, token, seek);
    }

    internal Page<Notice> Mine(Query query, string? noticeType, string? priority, string language)
    {
        var page = List(query, true, null, noticeType, priority);
        foreach (var row in page.Items) Translate(row, language);
        return page;
    }

    internal Task<FileObject> UploadAttachment(long id, FileUpload input, CancellationToken ct)
    {
        var draft = Managed(id);
        if (draft.Status is not ("DRAFT" or "RECONFIRM" or "APPROVED") || !InRange(draft, "edit")) throw Fault.Denied();
        return tenantFiles.Upload(input.File, "NOTICE_ATTACHMENT", id.ToString(), ct);
    }
}

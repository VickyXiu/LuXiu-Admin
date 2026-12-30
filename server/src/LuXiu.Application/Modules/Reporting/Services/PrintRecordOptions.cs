using System.Globalization;

namespace LuXiu.Application;

public sealed partial class Templates
{
    /// <summary>按预览或正式打印的授权范围查询，仅投影选项所需字段，避免读取正文、表单和文件内容。</summary>
    public Page<PrintRecordOption> RecordOptions(long id, long? versionId, Query query)
    {
        var template = Store.Get<PrintTemplate>(id);
        Active(template);
        var binding = versionId.HasValue ? PublishedSnapshot(template, versionId).Binding : template.Binding;
        if (binding is null or { Type: "report" }) return query.Slice<PrintRecordOption>([]);
        if (binding.Type != "oa") access.Require(ReportFields.Permission(binding.Type));
        var text = query.Text;
        query.SortOrder ??= "desc";
        return binding.Type switch
        {
            "user" => Read(users.Visible()
                .WhereIF(text != "", u => u.RealName.Contains(text) || u.Account.Contains(text))
                .Select(u => new User { Id = u.Id, RealName = u.RealName, Account = u.Account }),
                u => $"{u.RealName} · {u.Account}"),
            "org" => Read(orgs.Visible()
                .WhereIF(text != "", o => o.Name.Contains(text) || o.Code.Contains(text))
                .Select(o => new Organization { Id = o.Id, Name = o.Name, Code = o.Code }),
                o => $"{o.Name} · {o.Code}"),
            "notice" => Read(notices.ManagedRows()
                .WhereIF(text != "", n => n.Title.Contains(text))
                .Select(n => new Notice { Id = n.Id, Title = n.Title }), n => n.Title),
            "file" => Read(files.Library(false)
                .WhereIF(text != "", f => f.OriginalName.Contains(text))
                .Select(f => new FileObject { Id = f.Id, OriginalName = f.OriginalName }), f => f.OriginalName),
            "oa" => Read(approvals.Printable(binding.DefinitionId)
                .WhereIF(text != "", i => i.Title.Contains(text) || i.InitiatorName.Contains(text) || i.ProcessName.Contains(text))
                .Select(i => new OaInstance { Id = i.Id, Title = i.Title, InitiatorName = i.InitiatorName, ProcessName = i.ProcessName }),
                i => $"{i.Title} · {i.ProcessName} · {i.InitiatorName}"),
            _ => throw Invalid()
        };

        Page<PrintRecordOption> Read<T>(ISugarQueryable<T> rows, Func<T, string> label) where T : EntityBase, new()
        {
            var page = query.Read(rows);
            return new(page.Items.Select(item => new PrintRecordOption(item.Id.ToString(CultureInfo.InvariantCulture), label(item))).ToList(),
                page.Total, page.PageNumber, page.PageSize);
        }
    }
}

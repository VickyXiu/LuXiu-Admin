using System.Text.RegularExpressions;

namespace LuXiu.Application;

/// <summary>审批单的业务引用及跨流程版本关系。子流程绝不在运行中追随最新草稿。</summary>
internal static class OaBindingService
{
    private static Fault Invalid() => new(ErrorCodes.OaBindingInvalid);
    private static Fault InvalidChild() => new(ErrorCodes.OaSubprocessInvalid);

    internal static void Configure(Store db, OaDefinition row, OaDefinitionInput input)
    {
        row.BindingMode = input.BindingMode;
        if (input.BindingMode == "FORM_SCHEMA")
        {
            if (input.BusinessType != null || input.DetailRoute != null || input.FormId is not > 0) throw Invalid();
            row.FormId = db.Get<FormSchema>(input.FormId.Value).Id;
            row.BusinessType = row.DetailRoute = null;
            return;
        }
        if (input.BindingMode != "CUSTOM_ROUTE" || input.FormId.HasValue ||
            input.BusinessType is not { Length: > 0 and <= 64 } type || type != Key(type) ||
            input.DetailRoute is not { Length: >= 2 and <= 256 } route ||
            !Regex.IsMatch(route, @"\A/(?:[A-Za-z0-9_-]+/)*(?:[A-Za-z0-9_-]+|\{businessKey\})(?:/\{businessKey\}|\?[A-Za-z][A-Za-z0-9_]*=\{businessKey\})?\z") ||
            route.IndexOf("{businessKey}", StringComparison.Ordinal) != route.LastIndexOf("{businessKey}", StringComparison.Ordinal))
            throw Invalid();
        row.FormId = null;
        row.BusinessType = type;
        row.DetailRoute = route;
    }

    internal static OaInstance Create(OaVersion version, User user, string title, string? businessKey, string? businessType)
    {
        if (version.BindingMode == "CUSTOM_ROUTE")
        {
            if (businessType != null && businessType != version.BusinessType || businessKey is not { Length: > 0 and <= 128 } ||
                !Regex.IsMatch(businessKey, @"\A[A-Za-z0-9_-][A-Za-z0-9_.-]*\z")) throw Invalid();
        }
        else if (businessKey != null || businessType != null) throw Invalid();
        return new OaInstance
        {
            DefinitionId = version.DefinitionId, ProcessVersionId = version.Id, ProcessVersion = version.VersionNo,
            FormId = version.FormId, FormVersion = version.FormVersion, ProcessName = version.Name, Category = version.Category,
            Title = Required(title, 160), InitiatorId = user.Id, InitiatorName = user.RealName, InitiatorOrgId = user.OrgId,
            BindingMode = version.BindingMode, BusinessType = version.BusinessType, BusinessKey = businessKey,
            DetailRoute = version.DetailRoute?.Replace("{businessKey}", businessKey, StringComparison.Ordinal), Status = "RUNNING"
        };
    }

    private static Dictionary<string, long> Children(OaVersion version) =>
        version.ChildrenJson == null ? [] : OaFlowService.Read<Dictionary<string, long>>(version.ChildrenJson);

    internal static OaVersion Child(Store db, OaVersion version, OaNodeInput node)
    {
        var link = node.SubProcess!;
        var id = Children(version)[node.Key];
        var child = db.Get<OaVersion>(id);
        if (child.DefinitionId != link.DefinitionId ||
            !db.Rows<OaDefinition>().Any(d => d.Id == child.DefinitionId && d.Status == 1))
            throw InvalidChild();
        return child;
    }

    internal static Dictionary<string, long> Pin(Store db, OaDefinition parent, OaNodeInput[] tree, OaFormService form)
    {
        var result = new Dictionary<string, long>();
        var chain = new HashSet<long> { parent.Id };
        var total = 0;
        void Walk(OaVersion version)
        {
            if (chain.Count >= 6 || !chain.Add(version.DefinitionId) || ++total > 64) throw InvalidChild();
            foreach (var child in Children(version).Values) Walk(db.Get<OaVersion>(child));
            chain.Remove(version.DefinitionId);
        }
        var readable = OaFormService.MonitorPermissions(tree);
        foreach (var node in OaFlowService.Flatten(tree).Where(n => n.Type == "SUB_PROCESS"))
        {
            var link = node.SubProcess!;
            var id = Present(link.DefinitionId);
            var definition = db.Rows<OaDefinition>().First(d => d.Id == id && d.Status == 1 && d.PublishedVersion > 0)
                ?? throw InvalidChild();
            var version = OaDefinitionService.Active(db, definition);
            Walk(version);
            var nodes = OaFlowService.Read<OaNodeInput[]>(version.NodesJson);
            if (OaFlowService.Selections(nodes).Length > 0 ||
                version.BindingMode == "CUSTOM_ROUTE" && (parent.BindingMode != version.BindingMode || parent.BusinessType != version.BusinessType))
                throw InvalidChild();
            var childForm = OaFormService.Frozen(version);
            var map = link.FieldMap ?? [];
            foreach (var (target, source) in map)
            {
                if (source == null || !readable.ContainsKey(source) || !form.Fields.TryGetValue(source, out var field) ||
                    !childForm.Fields.TryGetValue(target, out var child) || child.Kind != field.Kind ||
                    nodes[0].FieldPermissions?.GetValueOrDefault(target) != "EDIT") throw InvalidChild();
            }
            if (childForm.Fields.Values.Any(f => f.Required == true && nodes[0].FieldPermissions![f.Key] == "EDIT" &&
                !map.ContainsKey(f.Key))) throw InvalidChild();
            result.Add(node.Key, version.Id);
        }
        return result;
    }
}

using System.Globalization;

namespace LuXiu.Application;

internal sealed class OaReferences : IDictionaryReferences
{
    public bool InUse(Store store, string code, string value) => code == OaFlow.CategoryCode &&
        (store.Rows<OaDefinition>().Any(d => d.Category == value) ||
         store.Rows<OaVersion>().Any(v => v.Category == value));
}

/// <summary>发布时验证有序树。节点只能向后执行或进入子序列，不允许任意出边和重复标识。</summary>
internal static class OaFlow
{
    internal const string CategoryCode = "oa_process_category";
    internal static string Write<T>(T value) => JsonSerializer.Serialize(value, JsonSerializerOptions.Web);
    internal static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web)!;
    internal static Fault Invalid() => new(ErrorCodes.OaFlowInvalid);
    internal static Fault AssigneeError() => new(ErrorCodes.OaAssigneeInvalid);

    private static bool ActiveValue(Store db, string code, string value)
    {
        var type = db.Rows<DictType>().First(x => x.Code == code && x.Status == 1);
        if (type == null) return false;
        var item = db.Rows<DictItem>().First(i => i.DictTypeId == type.Id && i.Value == value && i.Status == 1);
        return item?.Value == value;
    }

    internal static void ValidateCategory(Store db, string value)
    {
        if (!ActiveValue(db, CategoryCode, value)) throw new Fault(ErrorCodes.OaCategoryInvalid);
    }

    internal static IEnumerable<OaNodeInput> Flatten(IEnumerable<OaNodeInput> nodes)
    {
        foreach (var node in nodes)
        {
            yield return node;
            foreach (var branch in node.Branches ?? [])
                foreach (var child in Flatten(branch.Nodes)) yield return child;
        }
    }

    internal static OaSelection[] Selections(OaNodeInput[] nodes) => Flatten(nodes)
        .Where(n => n.Selector?.Type == "SELF_SELECT").Select(n => new OaSelection(n.Key, n.Name, n.Type)).ToArray();

    internal static IEnumerable<OaNode> Index(OaNodeInput[] nodes, long versionId, string? parent = null, int? branch = null)
    {
        foreach (var (i, node) in nodes.Index())
        {
            yield return new OaNode
            {
                ProcessVersionId = versionId, NodeKey = node.Key, Name = node.Name, NodeType = node.Type,
                ParentKey = parent, BranchIndex = branch, SortNo = i,
                ConfigJson = Write(node with { Branches = node.Branches?.Select(b => b with { Nodes = [] }).ToArray() })
            };
            foreach (var (j, lane) in (node.Branches ?? []).Index())
                foreach (var child in Index(lane.Nodes, versionId, node.Key, j)) yield return child;
        }
    }

    internal static void Validate(Store db, OaCandidates candidates, OaNodeInput[] nodes, OaForm form)
    {
        if (nodes.Length < 3 || nodes[0]?.Type != "START" || nodes[^1]?.Type != "END") throw Invalid();
        HashSet<string> keys = new(StringComparer.OrdinalIgnoreCase);
        bool approval = false;
        void Visit(OaNodeInput[] sequence, int depth)
        {
            if (depth > 6 || sequence is not { Length: > 0 }) throw Invalid();
            foreach (var (i, node) in sequence.Index())
            {
                if (node == null || string.IsNullOrWhiteSpace(node.Name) || node.Name.Length > 100 ||
                    Key(node.Key) != node.Key || !keys.Add(node.Key) || keys.Count > 150 ||
                    node.Type is not ("START" or "END" or "APPROVAL" or "CC" or "CONDITION" or "PARALLEL" or "INCLUSIVE" or "SUB_PROCESS") ||
                    node.Type == "START" && (depth != 0 || i != 0) ||
                    node.Type == "END" && (depth != 0 || i != sequence.Length - 1)) throw Invalid();
                if (node.Type is "APPROVAL" or "CC")
                {
                    ValidateSelector(db, candidates, node.Selector, node.Type == "CC", form);
                    if (node.EmptyPolicy is not ("MANAGER" or "ADMIN" or "AUTO_PASS")) throw AssigneeError();
                }
                else if (node.Selector != null || node.EmptyPolicy != null) throw Invalid();

                if (node.Type == "APPROVAL")
                {
                    approval = true;
                    if (node.Mode is not ("OR" or "AND" or "RATIO" or "SEQ") ||
                        (node.Mode == "RATIO" ? node.Ratio is not (>= 1 and <= 100) : node.Ratio != null))
                        throw Invalid();
                }
                else if (node.Mode != null || node.Ratio != null) throw Invalid();

                if (node.Type == "SUB_PROCESS")
                {
                    approval = true;
                    if (node.SubProcess is not { DefinitionId: > 0, Mode: "SYNC" or "ASYNC" })
                        throw new Fault(ErrorCodes.OaSubprocessInvalid);
                }
                else if (node.SubProcess != null) throw Invalid();
                ValidatePolicy(node, form, candidates);
                if (node.Type is "START" or "APPROVAL" or "CC") form.ValidateAccess(node);
                else if (node.FieldPermissions is { Count: > 0 }) throw Invalid();

                if (node.Type is "CONDITION" or "PARALLEL" or "INCLUSIVE")
                {
                    if (node.Branches is not { Length: >= 2 and <= 20 } || node.Branches.Any(b => b == null)) throw Invalid();
                    ValidateLanes(db, form, node);
                    foreach (var lane in node.Branches) Visit(lane.Nodes, depth + 1);
                }
                else if (node.Branches is { Length: > 0 }) throw Invalid();
            }
        }
        Visit(nodes, 0);
        if (!approval) throw Invalid();
    }

    private static void ValidateSelector(Store db, OaCandidates candidates, OaSelector? rule, bool copy, OaForm form)
    {
        if (rule == null) throw AssigneeError();
        var ids = rule.Ids ?? [];
        if (rule.Type == "MANAGER_CHAIN" && (rule.UntilRoleId != null || rule.UntilPositionId != null))
        {
            if (rule.Levels != null || rule.Field != null || ids.Length != 0 ||
                rule.UntilRoleId.HasValue == rule.UntilPositionId.HasValue ||
                rule.UntilRoleId is long roleId && !db.Rows<Role>().Any(r => r.Id == roleId && r.Status == 1) ||
                rule.UntilPositionId is long posId && !db.Rows<Position>().Any(p => p.Id == posId && p.Status == 1))
                throw AssigneeError();
            return;
        }
        if (rule.UntilRoleId != null || rule.UntilPositionId != null) throw AssigneeError();
        if (rule.Type == "FORM_USER")
        {
            if (rule.Field == null || !form.Fields.TryGetValue(rule.Field, out var f) ||
                f.Kind is not ("user" or "select" or "integer") || ids.Length > 0 || rule.Levels != null)
                throw AssigneeError();
            return;
        }
        if (rule.Field != null) throw AssigneeError();
        if (rule.Type is "MANAGER" or "MANAGER_CHAIN")
        {
            if (rule.Levels is not (>= 1 and <= 20) || ids.Length != 0) throw AssigneeError();
            return;
        }
        if (rule.Levels != null) throw AssigneeError();
        if (rule.Type is "ORG_LEADER" or "SELF_SELECT")
        {
            if (ids.Length > 0) throw AssigneeError();
            return;
        }
        if (ids.Length is < 1 or > 100 || ids.Distinct().Count() != ids.Length || ids.Any(id => id <= 0)) throw AssigneeError();
        var count = rule.Type switch
        {
            "USER" => candidates.Filter(ids, copy).Length,
            "ROLE" => db.Rows<Role>().Count(x => ids.Contains(x.Id) && x.Status == 1),
            "POSITION" => db.Rows<Position>().Count(x => ids.Contains(x.Id) && x.Status == 1),
            _ => throw AssigneeError()
        };
        if (count != ids.Length) throw AssigneeError();
    }

    private static Fault ConditionError() => new(ErrorCodes.OaConditionInvalid);

    private static void ValidateLanes(Store db, OaForm form, OaNodeInput node)
    {
        var lanes = node.Branches!;
        if (node.Type == "PARALLEL")
        {
            if (lanes.Any(b => b.Priority != null || b.Conditions is { Length: > 0 })) throw ConditionError();
            return;
        }
        if (lanes.Any(b => b.Priority is null or < 0) || lanes.Select(b => b.Priority).Distinct().Count() != lanes.Length)
            throw ConditionError();
        foreach (var (i, lane) in lanes.OrderBy(b => b.Priority).Index())
        {
            var rules = lane.Conditions ?? [];
            if (rules.Length > 20 || (rules.Length == 0) != (i == lanes.Length - 1)) throw ConditionError();
            foreach (var rule in rules) ValidateCondition(db, form, rule);
        }
    }

    private static void ValidateCondition(Store db, OaForm form, OaCondition rule)
    {
        if (rule == null || string.IsNullOrWhiteSpace(rule.Value) || rule.Value.Length > 256 ||
            rule.Operator is not ("EQ" or "NE" or "GT" or "GE" or "LT" or "LE")) throw ConditionError();
        bool equality = rule.Operator is "EQ" or "NE";
        if (rule.Source is "ORG" or "POSITION")
        {
            if (!equality || rule.Field != null || rule.DictCode != null ||
                !long.TryParse(rule.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ||
                !(rule.Source == "ORG" ? db.Rows<Organization>().Any(x => x.Id == id && x.Status == 1)
                    : db.Rows<Position>().Any(x => x.Id == id && x.Status == 1))) throw ConditionError();
            return;
        }
        if (rule.Field == null || !form.Fields.TryGetValue(rule.Field, out var field)) throw ConditionError();
        if (rule.Source == "FIELD" && field.Kind == "integer" && rule.DictCode == null &&
            decimal.TryParse(rule.Value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _)) return;
        if (rule.Source == "DICT" && equality && field.Kind == "select" && !string.IsNullOrWhiteSpace(rule.DictCode) &&
            field.Options!.Any(o => o.Disabled != true && OaForm.Text(o.Value) == rule.Value) &&
            ActiveValue(db, rule.DictCode, rule.Value)) return;
        throw ConditionError();
    }

    // 以整数交叉相乘比较比例，避免先舍入百分比而提前通过。
    internal static bool Passed(string mode, int? ratio, int votes, int total) => mode switch
    {
        "OR" => votes > 0,
        "AND" or "SEQ" => votes == total,
        "RATIO" when ratio is >= 1 and <= 100 => votes * 100L >= ratio.Value * (long)total,
        _ => throw Invalid()
    };

    internal static bool Matches(OaCondition condition, Dictionary<string, JsonElement> data, long[] orgs, long[] positions)
    {
        bool Compare(bool equal) => condition.Operator == "EQ" ? equal : !equal;
        if (condition.Source is "ORG" or "POSITION")
            return Compare((condition.Source == "ORG" ? orgs : positions).Contains(long.Parse(condition.Value, CultureInfo.InvariantCulture)));
        if (!data.TryGetValue(condition.Field!, out var value) || value.ValueKind == JsonValueKind.Null) return false;
        if (condition.Source == "DICT")
            return Compare(value.ValueKind == JsonValueKind.Array
                ? value.EnumerateArray().Any(i => OaForm.Text(i) == condition.Value) : OaForm.Text(value) == condition.Value);
        var left = value.GetDecimal();
        var right = decimal.Parse(condition.Value, CultureInfo.InvariantCulture);
        return condition.Operator switch
        {
            "GT" => left > right, "GE" => left >= right, "LT" => left < right,
            "LE" => left <= right, _ => Compare(left == right)
        };
    }

    private static void ValidatePolicy(OaNodeInput node, OaForm form, OaCandidates candidates)
    {
        if (node.Type != "APPROVAL")
        {
            if (node.SelfPolicy != null || node.SkipRepeated != null || node.ResubmitMode != null ||
                node.AllowedActions != null || node.SignatureRequired != null || node.CandidatePool != null || node.Sla != null)
                throw Invalid();
            return;
        }
        if (node.SelfPolicy is not (null or "AUTO_APPROVE" or "MANAGER") ||
            node.ResubmitMode is not (null or "RESTART" or "DIRECT_BACK") ||
            node.CandidatePool == true && node.Mode != "OR") throw Invalid();
        if (node.AllowedActions is { } actions && (actions.Length != actions.Distinct().Count() ||
            !actions.Any(a => a is "APPROVE" or "REJECT") ||
            actions.Any(a => a is not ("APPROVE" or "REJECT" or "RETURN" or "TRANSFER" or "DELEGATE" or
                "ADD_BEFORE" or "ADD_AFTER" or "REMOVE_SIGN" or "CC" or "CLAIM" or "UNCLAIM")) ||
            node.CandidatePool == true && !actions.Contains("CLAIM") ||
            node.CandidatePool != true && actions.Any(a => a is "CLAIM" or "UNCLAIM"))) throw Invalid();

        var manual = node.SignatureRequired == true || form.Fields.Values.Any(f =>
            f.Required == true && node.FieldPermissions?.GetValueOrDefault(f.Key) == "EDIT");
        if (manual && (node.SelfPolicy == "AUTO_APPROVE" || node.SkipRepeated == true || node.EmptyPolicy == "AUTO_PASS"))
            throw Invalid();
        if (node.Sla is not { } sla) return;
        if (sla.Hours is not (> 0 and <= 87600) || decimal.Round(sla.Hours.Value, 3) != sla.Hours ||
            sla.Action is not ("REMIND" or "ESCALATE" or "AUTO_APPROVE" or "AUTO_REJECT") ||
            (sla.Action == "ESCALATE" ? sla.EscalateTo switch
            {
                "MANAGER" => sla.TargetUserId != null,
                "USER" => sla.TargetUserId is not long uid || candidates.Filter([uid], false).Length != 1,
                _ => true
            } : sla.EscalateTo != null || sla.TargetUserId != null) ||
            sla.Action == "AUTO_APPROVE" && manual || sla.Action == "AUTO_REJECT" && node.SignatureRequired == true)
            throw new Fault(ErrorCodes.OaSlaInvalid);
    }

    // 预览与实际流转共用。包容分支仅在所有非空条件都未命中时走兜底。
    internal static int[] SelectBranches(OaNodeInput node, Dictionary<string, JsonElement> data, OaState state)
    {
        var ordered = node.Branches!.Index().OrderBy(b => b.Item.Priority).ToArray();
        if (node.Type == "PARALLEL") return ordered.Select(b => b.Index).ToArray();
        var matches = ordered.Where(b => b.Item.Conditions is { Length: > 0 } rules &&
            rules.All(c => Matches(c, data, state.Organizations, state.Positions))).Select(b => b.Index).ToArray();
        if (matches.Length == 0) return [ordered[^1].Index];
        return node.Type == "CONDITION" ? [matches[0]] : matches;
    }
}

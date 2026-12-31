using Elsa.Workflows;
using Elsa.Workflows.Activities;
using System.Globalization;

namespace LuXiu.Application;

/// <summary>把已校验的设计器条件绑定为 Elsa 的强类型委托表达式，不接受客户端脚本。</summary>
internal static class OaGatewayService
{
    internal static IActivity Build(OaNodeInput node, Dictionary<string, JsonElement> data, OaParticipation people,
        Func<int, IActivity> branch)
    {
        var id = $"gateway:{node.Key}";
        var lanes = node.Branches!;
        // 只有定向退回、管理跳转重入才有已选路径。普通恢复由 Elsa 持久化的子活动和完成回调接管。
        var selected = people.Branches.GetValueOrDefault(node.Key)?.ToHashSet();
        if (node.Type == "PARALLEL")
            return new Fork
            {
                Id = id, JoinMode = ForkJoinMode.WaitAll,
                Branches = lanes.Index().Select(lane => (IActivity)new If(() => selected == null || selected.Contains(lane.Index))
                {
                    Id = $"include:{node.Key}:{lane.Index}", Then = branch(lane.Index)
                }).ToArray()
            };

        var inclusive = node.Type == "INCLUSIVE";
        var ordered = lanes.Index().OrderBy(pair => pair.Item.Priority).ToArray();
        var gateway = new Switch
        {
            Id = id, Mode = new(inclusive ? SwitchMode.MatchAny : SwitchMode.MatchFirst),
            Default = branch(ordered[^1].Index)
        };
        // Elsa 默认按入队顺序调度；只注册有条件的分支，最后一条仅供 Default 使用。
        foreach (var (index, lane) in ordered.SkipLast(1))
        {
            var conditions = lane.Conditions!.Select(rule => Bind(rule, data, people)).ToArray();
            gateway.Cases.Add(new SwitchCase(index.ToString(CultureInfo.InvariantCulture),
                () => selected?.Contains(index) ?? conditions.All(test => test()), branch(index)));
        }
        return gateway;
    }

    internal static Func<bool> Bind(OaCondition rule, Dictionary<string, JsonElement> data, OaParticipation people)
    {
        var equal = rule.Operator == "EQ";
        if (rule.Source is "ORG" or "POSITION")
        {
            var id = long.Parse(rule.Value, CultureInfo.InvariantCulture);
            return () => (rule.Source == "ORG" ? people.Organizations : people.Positions).Contains(id) == equal;
        }

        // 字段在活动运行时取值，前置审批节点本次提交的数据也必须参与选路。
        bool HasValue(out JsonElement value) => data.TryGetValue(rule.Field!, out value) && value.ValueKind != JsonValueKind.Null;
        if (rule.Source == "DICT")
            return () => HasValue(out var value) && (value.ValueKind == JsonValueKind.Array
                ? value.EnumerateArray().Any(item => OaFormService.Text(item) == rule.Value)
                : OaFormService.Text(value) == rule.Value) == equal;

        var target = decimal.Parse(rule.Value, CultureInfo.InvariantCulture);
        Func<decimal, bool> comparison = rule.Operator switch
        {
            "GT" => n => n > target, "GE" => n => n >= target, "LT" => n => n < target,
            "LE" => n => n <= target, "EQ" => n => n == target, "NE" => n => n != target,
            _ => throw OaFlowService.Invalid()
        };
        return () => HasValue(out var value) && comparison(value.GetDecimal());
    }
}

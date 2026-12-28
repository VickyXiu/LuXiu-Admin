namespace LuXiu.Application;

internal sealed partial class OaRuntime
{
    private sealed record Vote(User User, User Receiver, string? Automatic);

    // 并行网关的兄弟分支不互为前驱，汇合后也只看各命中分支末端的审批结果。
    private HashSet<long> PreviousApprovers(string target)
    {
        HashSet<long> previous = [];
        string[] Walk(OaNodeInput[] sequence, string[] preceding)
        {
            foreach (var node in sequence)
            {
                if (node.Key == target)
                {
                    foreach (var key in preceding)
                        if (state.ApprovedBy.TryGetValue(key, out var ids)) previous.UnionWith(ids);
                    break;
                }
                if (node.Branches is { Length: > 0 } lanes)
                {
                    var input = preceding;
                    preceding = lanes.SelectMany(l => Walk(l.Nodes, input)).ToArray();
                }
                else preceding = node.Type == "APPROVAL" ? [node.Key] : [];
            }
            return preceding;
        }
        Walk(tree, []);
        return previous;
    }

    private Vote[] Plan(OaNodeInput node)
    {
        var seen = new HashSet<long>();
        var previous = node.SkipRepeated == true ? PreviousApprovers(node.Key) : [];
        List<Vote> votes = [];
        foreach (var user in people.Resolve(node))
        {
            var receiver = Receiver(user);
            if (receiver.Id == instance.InitiatorId && node.SelfPolicy == "MANAGER")
                receiver = Receiver(people.Manager(instance.InitiatorId));
            if (receiver.Id == instance.InitiatorId && node.SelfPolicy == "MANAGER" || !seen.Add(receiver.Id))
                throw new Fault(ErrorCodes.OaDelegateInvalid);
            var automatic = node.SelfPolicy == "AUTO_APPROVE" && receiver.Id == instance.InitiatorId
                ? "AUTO_APPROVE" : previous.Contains(receiver.Id) ? "AUTO_SKIP" : null;
            votes.Add(new(user, receiver, automatic));
        }
        return votes.ToArray();
    }

    internal OaRouteStep[] Preview(Dictionary<string, JsonElement> values, Dictionary<string, long[]>? selections)
    {
        Prepare(values, selections);
        static OaPerson Person(User user) => new(user.Id, user.RealName);
        List<OaRouteStep> steps = [];
        void Visit(OaNodeInput[] sequence)
        {
            foreach (var node in sequence)
            {
                var votes = node.Type == "APPROVAL" ? Plan(node) : [];
                var peopleToCopy = node.Type == "CC" ? people.Resolve(node) : [];
                var branches = node.Branches is { Length: > 0 } ? OaFlow.SelectBranches(node, data, state) : [];
                OaRouteStep[] children = [];
                if (node.Type == "SUB_PROCESS")
                {
                    var (child, mapped) = Child(node);
                    children = child.Preview(mapped, null);
                }
                OaPerson[] Receivers(string? action) =>
                    votes.Where(v => v.Automatic == action).Select(v => Person(v.Receiver)).ToArray();
                steps.Add(new(node.Key, node.Name, node.Type, node.Mode ?? node.SubProcess?.Mode,
                    Receivers(null), peopleToCopy.Select(Person).ToArray(),
                    Receivers("AUTO_APPROVE"), Receivers("AUTO_SKIP"), branches, children));
                // 或签、比例签的实际同意人未知，预览不预先假定候选人全部同意。
                if (node.Type == "APPROVAL")
                    state.ApprovedBy[node.Key] = votes.Where(v => v.Automatic != null || node.Mode is "AND" or "SEQ" ||
                        votes.Length == 1).Select(v => v.Receiver.Id).ToArray();
                foreach (var index in branches) Visit(node.Branches![index].Nodes);
            }
        }
        Visit(tree);
        return steps.ToArray();
    }
}

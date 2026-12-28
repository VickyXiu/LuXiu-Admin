namespace LuXiu.Application;

/// <summary>只投影发布树的拓扑和本轮状态。设计配置和执行游标均不返回给查看人。</summary>
internal static class OaGraphProjection
{
    internal static OaFlowGraph Create(OaNodeInput[] tree, OaInstance instance, OaRecord[] records)
    {
        var state = OaFlow.Read<OaState>(instance.StateJson);
        // 受托人可以反馈拒绝意见，只有最终拒绝才标为拒绝节点。
        var rejected = instance.Status == "REJECTED" ? records.Last(r => r.Action is "REJECT" or "AUTO_REJECT" or "SUB_REJECT").NodeKey : null;
        List<OaGraphNode> nodes = [];
        List<OaGraphEdge> edges = [];

        OaGraphStatus Status(OaNodeInput node)
        {
            if (node.Key == rejected) return OaGraphStatus.Rejected;
            if (instance.Status == "RETURNED" && node.Type == "START" ||
                instance.Status == "RUNNING" && (state.Active.ContainsKey(node.Key) || state.WaitingFor.ContainsKey(node.Key))) return OaGraphStatus.Current;
            if (state.Done.Contains(node.Key) || state.Choices.ContainsKey(node.Key) || state.Lanes.ContainsKey(node.Key)) return OaGraphStatus.Passed;
            // 并行网关要等汇合才写入 Done，但只要其中一条分支已到达，入口就已经分派。
            if (node.Type == "PARALLEL" && node.Branches!.Any(b => OaFlow.Flatten(b.Nodes).Any(n =>
                    state.Done.Contains(n.Key) || state.Active.ContainsKey(n.Key) || n.Key == rejected)))
                return OaGraphStatus.Passed;
            return OaGraphStatus.Pending;
        }

        // 每条分支的末端都连向父序列中的下一个节点，嵌套网关位于末尾时继续使用外层汇合点。
        void Visit(OaNodeInput[] sequence, string? join)
        {
            foreach (var (index, node) in sequence.Index())
            {
                nodes.Add(new(node.Key, node.Type, node.Name, Status(node)));
                var next = index + 1 < sequence.Length ? sequence[index + 1].Key : join;
                if (node.Branches is { Length: > 0 })
                {
                    foreach (var (lane, branch) in node.Branches.Index())
                    {
                        edges.Add(new(node.Key, branch.Nodes[0].Key, lane));
                        Visit(branch.Nodes, next);
                    }
                }
                else if (next != null) edges.Add(new(node.Key, next, null));
            }
        }

        Visit(tree, null);
        return new(nodes.ToArray(), edges.ToArray());
    }
}

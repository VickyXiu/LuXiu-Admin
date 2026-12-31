namespace LuXiu.Application;

public sealed partial class OaProcesses
{
    internal OaInstance Claim(long taskId, OaActionInput input, bool claim) =>
        Change(() => ForTask(taskId), r => r.Claim(taskId, input, claim));

    internal OaBatchResult[] Batch(OaBatchInput input)
    {
        if (input.Items is not { Length: >= 1 and <= 100 } || input.Items.Any(i => i?.TaskId is not > 0 || i.Version is not >= 0)
            || input.Items.Select(i => i.TaskId).Distinct().Count() != input.Items.Length)
            throw new Fault(ErrorCodes.OaBatchInvalid);
        var comment = Optional(input.Comment, 1000);
        return input.Items.Select(item =>
        {
            var id = item.TaskId!.Value;
            try
            {
                return Db.Atomic(() =>
                {
                    var runtime = ForTask(id);
                    if (runtime.BatchSkip(id, item.Version) is { } reason) return new OaBatchResult(id, "SKIPPED", reason);
                    runtime.Apply(r => r.Decide(id, item.Version, true, comment, null, files, null, null));
                    runtime.Commit();
                    return new OaBatchResult(id, "APPROVED", null);
                });
            }
            catch (Fault error) { return new OaBatchResult(id, "FAILED", error.Code); }
        }).ToArray();
    }

    internal OaInstance Force(long id, OaForceTransferInput input) => Db.Atomic(() =>
    {
        var runtime = Runtime(id);
        runtime.ApplyTransfer(input);
        return runtime.Commit();
    });

    internal OaInstance Terminate(long id, OaTerminateInput input) => Change(() => Runtime(id), r => r.Terminate(input));
    internal OaInstance Jump(long id, OaJumpInput input) => Change(() => Runtime(id), r => r.Jump(input));

    internal Page<OaComment> Comments(long id, Query q, string? scope)
    {
        Detail(id, null, null, scope);
        return q.Read(Db.Rows<OaComment>().Where(c => c.InstanceId == id));
    }

    internal OaComment Comment(long id, OaCommentInput input, string? scope) => Db.Atomic(() =>
    {
        var detail = Detail(id, null, null, scope);
        var mentions = input.MentionUserIds ?? [];
        var participants = detail.Tasks.Where(t => t.ActivatedAt.HasValue).Select(t => t.AssigneeId)
            .Concat(detail.Copies.Select(c => c.RecipientId)).Append(detail.Instance.InitiatorId).ToHashSet();
        if (mentions.Length > 50 || mentions.Distinct().Count() != mentions.Length || mentions.Any(uid => !participants.Contains(uid)))
            throw new Fault(ErrorCodes.OaMentionInvalid);
        var names = mentions.Length == 0 ? [] : Db.Rows<User>().Where(u => mentions.Contains(u.Id) && u.Status == 1)
            .Select(u => new { u.Id, u.RealName }).ToList().Select(u => new OaPerson(u.Id, u.RealName)).ToArray();
        if (names.Length != mentions.Length) throw new Fault(ErrorCodes.OaMentionInvalid);
        var row = Db.Add(new OaComment
        {
            InstanceId = id, Content = Required(input.Content, 2000), MentionsJson = OaFlow.Write(names)
        });
        inbox.Mention(Db, detail.Instance, row, mentions);
        return row;
    });
}

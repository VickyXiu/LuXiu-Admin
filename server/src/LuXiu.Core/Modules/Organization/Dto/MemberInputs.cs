namespace LuXiu.Core;

/// <summary>本次批量调整的成员标识。</summary>
public record RoleMemberInput(long[] UserIds);

/// <summary>实际更新成员数量。</summary>
public record MemberResult(int UpdatedCount);

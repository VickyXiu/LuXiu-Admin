/// <summary>对开放应用可见的账号基本信息。</summary>
/// <param name="Id">账号标识。</param>
/// <param name="RealName">真实姓名。</param>
/// <param name="OrgId">组织标识。</param>
/// <param name="Status">启停状态。</param>
public record OpenUser(long Id, string RealName, long OrgId, int Status);

namespace LuXiu.Core;

/// <summary>已授权可用报表。</summary>
public interface IMenuReports
{
    /// <summary>当前租户可用的报表编号。</summary>
    HashSet<long> AvailableReports();
}

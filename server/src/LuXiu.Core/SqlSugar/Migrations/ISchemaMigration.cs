namespace LuXiu.Core;

/// <summary>单个可重复执行的结构或数据升级步骤。</summary>
public interface ISchemaMigration
{
    /// <summary>按字典序递增的唯一版本号。</summary>
    string Version { get; }
    /// <summary>迁移名称。</summary>
    string Name { get; }
    /// <summary>参与校验的不可变脚本或声明式变更内容。</summary>
    string Definition { get; }
    /// <summary>实施变更，必须能从上次中断位置安全重试。</summary>
    void Apply(Store store);
}

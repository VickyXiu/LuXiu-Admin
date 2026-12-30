namespace LuXiu.Core;

/// <summary>由组合层提供当前产品的全量模型清单和已发布迁移。</summary>
public interface ISchemaPlan
{
    /// <summary>用于识别主库实体中不可公开的列。</summary>
    IReadOnlyList<Type> MainTables { get; }
    /// <summary>返回当前版本应存在的实体，不改变历史迁移基线。</summary>
    IEnumerable<Type> ExpectedTables(bool main);
    /// <summary>获取目标物理库的有序迁移。</summary>
    SchemaMigrationRunner For(Store store);
}

/// <summary>随主库初始化一起执行的业务模块种子。</summary>
public interface IModuleSeed
{
    /// <summary>在启动事务中补齐缺失数据。</summary>
    void Apply(Store main);
    /// <summary>只升级既有企业的模块数据，保留开户授权范围。</summary>
    void UpgradeTenant(Store tenant) { }
    /// <summary>复制模块基础数据。</summary>
    void CopyTo(TenantSnapshot snapshot) { }
}

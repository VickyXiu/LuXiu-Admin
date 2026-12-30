namespace LuXiu.Core;

/// <summary>从宿主已注册的接口文档读取运行时契约。</summary>
public interface IInterfaceDocs
{
    /// <summary>按控制器分组读取接口及其授权元数据。</summary>
    InterfaceGroup[] Read(bool english);
}

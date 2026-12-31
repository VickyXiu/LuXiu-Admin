using Mapster;

namespace LuXiu.Core;

/// <summary>宿主和企业统一从工作区接口映射站点品牌，不读取连接信息。</summary>
internal sealed class SiteBrandMappingService : IRegister
{
    public void Register(TypeAdapterConfig config) =>
        config.NewConfig<IWorkspace, SiteBranding>().MapToConstructor(true)
            .Map(target => target.LoginBackground, source => source.LoginBackground);
}

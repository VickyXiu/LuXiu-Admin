using Mapster;

namespace LuXiu.Core;

/// <summary>岗位、角色选项只映射标识、编码和名称。调用方负责查询与授权。</summary>
internal sealed class OrganizationMappingService : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Position, Option>().MapToConstructor(true);
        config.NewConfig<Role, Option>().MapToConstructor(true);
    }
}

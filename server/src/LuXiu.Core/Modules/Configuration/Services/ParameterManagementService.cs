namespace LuXiu.Core;

/// <summary>管理参数变更后的会话策略，只在保存成功且策略要求时裁剪会话。</summary>
public sealed class ParameterManagementService(ParameterService service, Database db, RefreshTickets tickets,
    DictionaryService dictionaries, LanguageService languages)
{
    internal OutputLabels Labels(string language) => new(dictionaries, languages, language, ["orgType"]);

    internal Parameter Update(long id, ParameterInput input, OutputLabels labels) => Changed(service.Save(id, input, labels));

    internal Parameter Reset(long id, OutputLabels labels) => Changed(service.Reset(id, labels));

    private Parameter Changed(Parameter row)
    {
        if (row.Code is "auth.session_limit" or "auth.session_limit_apply" &&
            service.Policy("auth.session_limit_apply") == "IMMEDIATE")
            tickets.Trim(db.Context.Owner, int.Parse(service.Policy("auth.session_limit")));
        return row;
    }
}

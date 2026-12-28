namespace LuXiu.Application;

/// <summary>一种语种的公告标题和正文，空值表示删除对应翻译。</summary>
public record NoticeTranslation(string LangCode, string? Title, string? Content);
/// <summary>公告译文更新，提交当前行版本和内容版本。</summary>
public record NoticeTranslationBatch(int Version, int ContentVersion, NoticeTranslation[] Translations);
/// <summary>用于内容编辑的原文与翻译。</summary>
public record NoticeLanguages(string Title, string Content, int Version, int ContentVersion, NoticeTranslation[] Translations);

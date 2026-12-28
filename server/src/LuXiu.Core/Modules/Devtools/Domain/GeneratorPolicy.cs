namespace LuXiu.Core;

internal static class GeneratorPolicy
{
    internal static readonly System.Text.RegularExpressions.Regex Identifier = new(@"\A[A-Za-z_][A-Za-z0-9_]{0,99}\z");
}

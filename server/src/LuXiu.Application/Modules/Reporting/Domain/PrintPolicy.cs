namespace LuXiu.Application;

internal static class PrintPolicy
{
    internal static string Orientation(string? value) => Required(value, 32).ToUpperInvariant() switch
    {
        "PORTRAIT" => "PORTRAIT",
        "LANDSCAPE" => "LANDSCAPE",
        _ => throw new Fault(ErrorCodes.PrintOrientationInvalid)
    };
}

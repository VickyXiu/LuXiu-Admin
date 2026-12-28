namespace LuXiu.Core;

/// <summary>个人资料与头像格式校验。</summary>
internal static class ProfileRules
{
    internal static void Apply(User user, ProfileInput input)
    {
        user.RealName = Required(input.RealName, 64);
        user.NickName = Optional(input.NickName, 64);
        user.Phone = Phone(input.Phone);
        if (input.Gender.HasValue) user.Gender = input.Gender is >= 0 and <= 2 ? input.Gender : throw new Fault(ErrorCodes.UserGenderInvalid);
        if (input.Email != null)
        {
            var address = Email(input.Email);
            if (user.Email != address) user.EmailVerified = false;
            user.Email = address;
        }
    }

    internal static string Phone(string? phone)
    {
        var value = Optional(phone, 32);
        if (value != "" && !System.Text.RegularExpressions.Regex.IsMatch(value, @"^[0-9+() -]{5,32}\z"))
            throw new Fault(ErrorCodes.UserPhoneInvalid);
        return value;
    }

    internal static string Email(string? email)
    {
        var value = Optional(email, 128);
        if (value != "" && (!System.Net.Mail.MailAddress.TryCreate(value, out var mail) || mail.Address != value))
            throw new Fault(ErrorCodes.ProfileInvalid);
        return value;
    }

    internal static void CheckAvatar(string mime, ReadOnlySpan<byte> header)
    {
        var valid = mime switch
        {
            "image/png" => header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "image/jpeg" => header[..3].SequenceEqual(new byte[] { 255, 216, 255 }),
            "image/webp" => header[..4].SequenceEqual("RIFF"u8) && header[8..].SequenceEqual("WEBP"u8),
            _ => false
        };
        if (!valid) throw new Fault(ErrorCodes.AvatarInvalid);
    }
}

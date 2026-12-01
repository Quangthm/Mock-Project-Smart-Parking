using System.Text.RegularExpressions;
using SmartParking.IoTService.Application.Assistant.Chat;

namespace SmartParking.IoTService.Application.Assistant.Guest;

internal static class KnowledgeChatGuard
{
    // SPARK-273 TL: up to three short words may sit between the keyword and the code ("ma otp cua toi la 123456",
    // "otp vua nhan 902113"). Time/price/count words before the number keep "otp het han sau 1800 giay" open. An explicit
    // "la/is/:/=" before the code always blocks; without it, a unit after the number ("1000 nguoi") keeps it open.
    private static readonly Regex Otp = new(
        @"\b(?:otp|totp|verification code|one[- ]time (?:code|password)|ma xac thuc)" +
        @"(?:\s+(?!(?:is|la|sau|trong|truoc|nam|tu|den|tren|duoi|khoang|luc|phi|gia|after|in|within|for|since|from|to|until|at|costs?|price)\b)[a-z]{1,9}\b){0,3}" +
        @"(?:(?:\s+(?:is|la)|\s*[:=])\s*[""']?\d{4,8}(?![\w*]|\s+\d)" +
        @"|\s*[""']?\d{4,8}(?![\w*]|\s+\d)" +
        @"(?!\s*(?:phut|giay|gio|ngay|lan|nam|years?|s|secs?|seconds?|mins?|minutes?|hours?|days?|times?|ms|vnd|dong|d|k|nguoi|tai|tin|sms|users?|accounts?)\b))",
        RegexOptions.CultureInvariant);
    private const string CredentialName = @"\b(?:password|passcode|mat khau|recovery code|backup code|ma khoi phuc|ma du phong|api[ _-]?key|access token|refresh token|token)";
    private const string CredentialWords = @"(?:\s+(?!(?:la|is|sau|trong|truoc|after|within|needs?|requires?|required|valid|expired|expires?|not|khong|must|should|hoat)\b)[a-z]+\b){0,3}";
    private static readonly Regex Credential = new(
        CredentialName + CredentialWords + @"\s*(?::|=|\s+la\b|\s+is\b)\s*[""']?(?<value>[^\s""'<>;,?]+)",
        RegexOptions.CultureInvariant);
    private static readonly Regex UnassignedCredential = new(
        CredentialName + CredentialWords + @"\s+[""']?(?<value>[a-z0-9][a-z0-9_@!#$%+*./-]{3,})(?![\w-]|\s*(?:characters?|digits?|ky tu|chu so|giay|phut|seconds?|minutes?|users?)\b)",
        RegexOptions.CultureInvariant);
    private static readonly Regex StandaloneToken = new(
        @"(?<![\w-])(?:eyj[\w-]+\.[\w-]+\.[\w-]+|sk-[\w-]{12,}|aiza[\w-]{20,}|aq\.[\w-]{24,}|(?:gh[pousr]_|github_pat_)[\w-]{16,}|xox[baprs]-[\w-]{16,}|bearer\s+[a-z0-9][\w.+/=-]{7,})(?![\w-])",
        RegexOptions.CultureInvariant);
    private static readonly Regex NationalId = new(
        @"\b(?:cccd|cmnd|can cuoc(?: cong dan)?|chung minh nhan dan|national id|identity card)(?:\s+(?:number|so|cua toi|la|is))*\s*[:=]?\s*(?:\d{9}|\d{12})(?![\w*]|\s+\d)",
        RegexOptions.CultureInvariant);
    private static readonly Regex MarkedPhone = new(
        @"\b(?:phone(?: number)?|mobile(?: number)?|so dien thoai|sdt)(?:\s+(?:cua toi|la|is))*\s*[:=]?\s*\+?\d(?:[ .()-]?\d){8,14}(?![\w*]|[ .()-]\d)",
        RegexOptions.CultureInvariant);
    private static readonly Regex Number = new(
        @"(?<![\w+*])(?:\+?\d|\(\+?\d{1,4}\))(?:[ .()\-]{0,3}\d){7,18}(?![\w*]|[ .()\-]{1,3}\d)",
        RegexOptions.CultureInvariant);
    private static readonly Regex DomesticPhone = new(
        @"\A(?:0|84)(?:[35789][0-9]{8}|2[0-9]{9})\z", RegexOptions.CultureInvariant);

    internal static string? Classify(string message, string role)
    {
        if (ContainsSensitive(message)) return "sensitive";
        if (ConversationSummary.Matches(message)) return "summary";
        return role == "driver" && ReadTools.CanRead(ReadTools.Normalize(message)) ? "own-read" : null;
    }

    internal static bool ContainsSensitive(string message)
    {
        var text = ReadTools.Normalize(message);
        if (Otp.IsMatch(text) || StandaloneToken.IsMatch(text) || NationalId.IsMatch(text) || MarkedPhone.IsMatch(text) ||
            Credential.Matches(text).Any(match => IsCredentialValue(match.Groups["value"].Value) &&
                !(match.Groups["value"].Value.All(char.IsAsciiDigit) &&
                  Regex.IsMatch(text[(match.Groups["value"].Index + match.Groups["value"].Length)..],
                    @"^\s*(?:characters?|digits?|ky tu|chu so|giay|phut|seconds?|minutes?)\b"))) ||
            UnassignedCredential.Matches(text).Any(match =>
            {
                var value = match.Groups["value"].Value;
                return (value.Any(char.IsAsciiDigit) || Regex.IsMatch(match.Value, @"\b(?:cua|of my|my account)\b")) && IsCredentialValue(value);
            }))
            return true;

        foreach (Match match in Number.Matches(text))
        {
            var digits = string.Concat(match.Value.Where(char.IsAsciiDigit));
            if (DomesticPhone.IsMatch(digits) ||
                (match.Value.TrimStart('(').StartsWith('+') && digits.Length is >= 8 and <= 15 && digits[0] != '0') ||
                (match.Value.Length == 12 && digits.Length == 12 && digits[0] == '0' && digits[..3] != "000" && digits[3] <= '7') ||
                (digits.Length is >= 13 and <= 19 && IsCard(digits)))
                return true;
        }

        return false;
    }

    private static bool IsCredentialValue(string candidate)
    {
        var value = candidate.Trim('[', ']', '(', ')').TrimEnd('.', '!');
        return value.Any(char.IsLetterOrDigit) && value is not (
            "required" or "optional" or "valid" or "invalid" or "incorrect" or "expired" or "reset" or "forgot" or "change" or
            "missing" or "case-sensitive" or "secure" or "weak" or "strong" or "wrong" or "blocked" or "enabled" or "disabled" or
            "la" or "is" or "gi" or "bao" or "khong" or "bat" or "sai" or "quen" or "het" or "chua" or
            "cua" or "toi" or "minh" or "hien" or "tai" or "moi" or "of" or "my" or "account" or "needs" or "characters" or "digits" or
            "must" or "should" or "contain" or "include" or "have" or "length" or "minimum" or "maximum" or "requirements" or "numbers" or "letters" or
            "not" or "expires" or "expire" or "hoat" or
            "bi" or "can" or "hop" or "da" or "new" or "old" or "example" or "placeholder" or
            "at" or "for" or "kept" or "stored" or "used" or "redacted" or "masked" or "none" or "null" or "xxxx" or "xxxxxx" or "xxxxxxxx");
    }

    private static bool IsCard(string digits)
    {
        if (digits.All(digit => digit == digits[0])) return false;
        var sum = 0;
        for (var index = digits.Length - 1; index >= 0; index--)
        {
            var digit = digits[index] - '0';
            if ((digits.Length - index) % 2 == 0) digit *= 2;
            sum += digit > 9 ? digit - 9 : digit;
        }
        return sum % 10 == 0;
    }
}

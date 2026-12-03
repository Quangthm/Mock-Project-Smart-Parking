using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using SmartParking.IoTService.Application.Assistant.Chat;

namespace SmartParking.IoTService.Application.Assistant.Navigation;

internal static class AssistantPromptResources
{
    private const string ResourcePrefix = "SmartParking.IoTService.Application.Assistant.Navigation.";
    private static readonly Lazy<string> Prompt = new(() => Read("faq-llm-instructions.md"));
    private static readonly Lazy<IReadOnlyDictionary<string, string>> Sections = new(ReadSections);
    private static readonly Lazy<IReadOnlyDictionary<string, string?>> LabelRoles = new(ReadLabels);
    private static readonly Lazy<IReadOnlyList<string>> Labels = new(() => LabelRoles.Value.Keys.ToArray());
    private static readonly Lazy<IReadOnlyDictionary<string, (string Vi, string En)>> Routes = new(ReadRoutes);
    private static readonly ConcurrentDictionary<string, string[]> Forbidden = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, string[]> Allowed = new(StringComparer.Ordinal);

    internal static string Instructions => Prompt.Value;

    internal static string Navigation(string role) => Sections.Value["common"] + "\n\n" + Sections.Value[role];

    internal static IReadOnlyList<string> ScreenLabels => Labels.Value;

    // SPARK-273 TH: "role/action" -> route sentence of the [routes] section, used by the llm fallback only.
    internal static IReadOnlyDictionary<string, (string Vi, string En)> FallbackRoutes => Routes.Value;

    internal static string? FallbackRoute(string role, string action, bool en) =>
        Routes.Value.TryGetValue(role + "/" + action, out var route) ? en ? route.En : route.Vi : null;

    // Labels named in the Navigation the role receives. A cross-role route stays valid when that text states it.
    internal static IReadOnlyList<string> AllowedScreens(string role)
    {
        var navigation = Navigation(role);
        return Labels.Value.Where(label => Mentions(navigation, label)).ToArray();
    }

    internal static IReadOnlyList<string> ForbiddenScreens(string role) =>
        Forbidden.GetOrAdd(role, key => Labels.Value.Except(AllowedScreens(key), StringComparer.Ordinal).ToArray());

    // True when reply names at least one screen label that the role's Navigation supports.
    internal static bool NamesAllowedScreen(string role, string reply) =>
        Allowed.GetOrAdd(role, key => AllowedScreens(key).ToArray()).Any(label => Mentions(reply, label));

    // Returns the first screen label in reply that the role's Navigation does not support.
    internal static string? WrongScreen(string role, string reply) =>
        ForbiddenScreens(role).FirstOrDefault(label => Mentions(reply, label));

    // SPARK-273 TK Mục 1b: the role a label belongs to, from its "(role)" suffix in [labels]; null when unmarked.
    internal static string? LabelRole(string label) => LabelRoles.Value.GetValueOrDefault(label);

    // SPARK-273 TK Mục 1b: for Owner, Operator and Admin, a label of another role that their Navigation names (the
    // Owner price screens for Admin, the Driver account screens for personal parking) is valid only when the reply
    // names that role or account; otherwise the reply presents the screen as the user's own. Returns that label.
    // Best effort: the role word may appear anywhere in the reply, so "you can edit the owner's prices" passes. The
    // primary fix is the Navigation and prompt wording; this check only catches replies that never name the role.
    internal static string? OtherRoleScreen(string role, string reply)
    {
        if (role is not ("owner" or "operator" or "admin")) return null;
        string? withoutLabels = null;
        foreach (var label in AllowedScreens(role))
        {
            if (LabelRole(label) is not { } owner || owner == role || !Mentions(reply, label)) continue;
            // Role words inside labels ("Driver Support Tickets") do not count as naming the role.
            withoutLabels ??= ReadTools.Normalize(Labels.Value.OrderByDescending(other => other.Length)
                .Aggregate(reply, (text, other) => text.Replace(other, " ", StringComparison.Ordinal)));
            if (!(owner == "driver" ? DriverNamed : OwnerNamed).IsMatch(withoutLabels)) return label;
        }
        return null;
    }

    // Matched on the normalized reply (lower case, no marks).
    private static readonly Regex DriverNamed = new(@"\b(?:drivers?|nguoi lai|tai xe|lai xe|khach(?: hang)?|customers?)\b",
        RegexOptions.CultureInvariant);
    private static readonly Regex OwnerNamed = new(@"\b(?:owners?|chu bai|doanh nghiep|doi tac|business accounts?)\b",
        RegexOptions.CultureInvariant);

    private static bool Mentions(string text, string label)
    {
        for (var index = text.IndexOf(label, StringComparison.Ordinal); index >= 0;
             index = text.IndexOf(label, index + 1, StringComparison.Ordinal))
        {
            var end = index + label.Length;
            if ((index == 0 || !char.IsLetterOrDigit(text[index - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end])))
                return true;
        }
        return false;
    }

    // Lines "- Label" or "- Label (role)", in list order.
    private static IReadOnlyDictionary<string, string?> ReadLabels()
    {
        var labels = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var line in Sections.Value["labels"].Split('\n').Where(line => line.StartsWith("- ", StringComparison.Ordinal)))
        {
            var match = Regex.Match(line[2..].Trim(), @"^(?<label>.+?)(?: \((?<role>driver|owner)\))?$", RegexOptions.CultureInvariant);
            var label = match.Groups["label"].Value;
            if (label.Length > 0) labels.TryAdd(label, match.Groups["role"].Success ? match.Groups["role"].Value : null);
        }
        return labels;
    }

    // Lines "- role/action: tiếng Việt || English".
    private static IReadOnlyDictionary<string, (string Vi, string En)> ReadRoutes() => Sections.Value["routes"]
        .Split('\n')
        .Where(line => line.StartsWith("- ", StringComparison.Ordinal))
        .Select(line =>
        {
            var colon = line.IndexOf(": ", StringComparison.Ordinal);
            var text = line[(colon + 2)..].Split(" || ");
            if (colon < 0 || text.Length != 2) throw new InvalidOperationException("Invalid Assistant fallback route.");
            return (Key: line[2..colon].Trim(), Vi: text[0].Trim(), En: text[1].Trim());
        })
        .ToDictionary(route => route.Key, route => (route.Vi, route.En), StringComparer.Ordinal);

    private static IReadOnlyDictionary<string, string> ReadSections()
    {
        var text = Read("role-navigation.md");
        var headings = Regex.Matches(text, @"^## \[(?<role>[a-z]+)\]", RegexOptions.Multiline | RegexOptions.CultureInvariant);
        var sections = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index < headings.Count; index++)
        {
            var heading = headings[index];
            var end = index + 1 < headings.Count ? headings[index + 1].Index : text.Length;
            sections.Add(heading.Groups["role"].Value, text[heading.Index..end].Trim());
        }

        return sections;
    }

    private static string Read(string name)
    {
        using var stream = typeof(AssistantPromptResources).Assembly.GetManifestResourceStream(ResourcePrefix + name)
            ?? throw new InvalidOperationException("Missing embedded Assistant prompt resource.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n").Trim();
    }
}

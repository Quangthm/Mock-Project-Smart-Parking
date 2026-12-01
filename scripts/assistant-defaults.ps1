# Assistant-only, non-secret defaults. Never write a file or process environment here.
function Get-AssistantDefaults {
    return @{
        SMARTPARK_ASSISTANT_DOCKER_ENABLED = 'true'
        Assistant__Guest__ReleaseEnabled = 'true'
        Assistant__Chat__ReleaseEnabled = 'true'
        Assistant__Faq__Pipeline = 'llm'
        Assistant__Reads__User__Enabled = 'true'
        Assistant__Reads__User__Origin = 'https://user-service:8443'
        Assistant__Reads__Operations__Enabled = 'true'
        Assistant__Reads__Operations__Origin = 'https://operation-service:8443'
        Assistant__Reads__Search__Enabled = 'true'
        Assistant__Reads__Search__Origin = 'https://operation-service:8443'
        Assistant__Reads__Search__MaxAgeSeconds = '60'
        Assistant__Reads__Search__ClockSkewSeconds = '5'
    }
}

function Set-AssistantDefaults([System.Collections.IDictionary]$Settings) {
    foreach ($item in (Get-AssistantDefaults).GetEnumerator()) {
        # An explicit false, origin, or freshness value always wins over defaults.
        if ([string]::IsNullOrWhiteSpace([string]$Settings[$item.Key])) {
            $Settings[$item.Key] = $item.Value
        }
    }
}

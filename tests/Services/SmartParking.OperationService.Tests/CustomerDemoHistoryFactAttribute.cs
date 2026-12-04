namespace SmartParking.OperationService.Tests;

public sealed class CustomerDemoHistoryFactAttribute : FactAttribute
{
    public CustomerDemoHistoryFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SMARTPARK_CUSTOMER_DEMO_HISTORY_FIXTURE")))
            Skip = "Generate a customer-demo Preview and set SMARTPARK_CUSTOMER_DEMO_HISTORY_FIXTURE to history-contract.json. Uses only EF InMemory.";
    }
}

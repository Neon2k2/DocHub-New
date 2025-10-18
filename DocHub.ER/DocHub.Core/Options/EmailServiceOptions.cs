public class EmailServiceOptions
{
    public int StatusCheckIntervalMinutes { get; set; } = 5;
    public int AutoDeliveryDelayMinutes { get; set; } = 5;
    public bool SimulateDeliveryStatus { get; set; } = true;
}
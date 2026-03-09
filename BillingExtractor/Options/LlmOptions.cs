namespace BillingExtractor.Options;

public sealed class LlmOptions
{
    public const string SectionName = "Llm";

    public string ApiKey { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1beta/openai";

    public string Model { get; set; } = "gemini-3-flash-preview";
}

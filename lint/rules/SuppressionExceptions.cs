namespace Orux.Lint;

internal static class SuppressionExceptions
{
    internal static string? ApprovedRule(string file, string statement) =>
        (file, statement) switch
        {
            ("src/Orux.AI/Module/ModelRequest.cs",
                "EnableInvocableFunctionBypassing = true,") => "MAAI001",
            ("tests/qualification/HarnessReview/Program.cs",
                "DisableCompaction = true,") => "MAAI001",
            ("src/Orux.AI/Module/InferenceProviders.cs",
                "IChatClient sdk = api.GetResponsesClient().AsIChatClient(model);"
            ) => "OPENAI001",
            ("src/Orux.AI/Module/StatelessResponses.cs",
                "return value is ResponseResult r ? ModelReaderWriter.Write(r) : null;"
            ) => "OPENAI001",
            ("src/Orux.AI/Module/StatelessResponses.cs",
                "c.RawRepresentationFactory = _ => new CreateResponseOptions { " +
                "StoredOutputEnabled = false };") => "OPENAI001",
            _ => null,
        };
}

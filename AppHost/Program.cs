var builder = DistributedApplication.CreateBuilder(args);

builder.AddDotnetProject("badapi", "../BadApi/BadApi.csproj");

// The load tests need k6 on the PATH. Start them from the dashboard, one at a time.
foreach (var endpoint in new[] { "bad", "better", "good" })
{
    builder.AddExecutable($"ddos-{endpoint}", "k6", "..",
            "run", "-e", $"ENDPOINT={endpoint}", "--out", $"web-dashboard=export=DDoS/reports/{endpoint}.html", "DDoS/ddos.js")
        .WithExplicitStart();
}

builder.Build().Run();
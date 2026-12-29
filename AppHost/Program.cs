var builder = DistributedApplication.CreateBuilder(args);

builder.AddDotnetProject("badapi", "../BadApi/BadApi.csproj");

builder.AddDotnetProject("ddos-bad", "../DDoS/DDoS.csproj")
    .WithArgs(["bad"])
    .WithExplicitStart();

builder.AddDotnetProject("ddos-better", "../DDoS/DDoS.csproj")
    .WithArgs(["better"])
    .WithExplicitStart();

builder.AddDotnetProject("ddos-good", "../DDoS/DDoS.csproj")
    .WithArgs(["good"])
    .WithExplicitStart();

builder.Build().Run();
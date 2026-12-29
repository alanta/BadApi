using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using BadApi.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace BadApi.Tests;

// ⚠️ These tests guard the training material, not the security of the API.
// "Bad" endpoints must STAY vulnerable: when one of those tests fails, an upgrade or refactoring broke an exercise.
// The scenarios mirror the .http files. Every test gets its own API and database.
public abstract class ExerciseTest : IDisposable
{
    protected readonly WebApplicationFactory<Program> Server = new();
    protected readonly HttpClient Client;

    protected ExerciseTest() => Client = Server.CreateClient();

    public void Dispose()
    {
        Client.Dispose();
        Server.Dispose();
    }

    protected Task<HttpResponseMessage> Get(string url, string username, string password) =>
        Client.SendAsync(new HttpRequestMessage(HttpMethod.Get, url).WithBasicAuth(username, password));

    protected Task<HttpResponseMessage> PostXml(string url, string xml) =>
        Client.PostAsync(url, new StringContent(xml, Encoding.UTF8, "application/xml"));
}

public class When_running_the_account_exercise : ExerciseTest
{
    [Fact]
    public async Task Users_can_change_their_password()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/account/password")
        {
            Content = JsonContent.Create("newpassword")
        }.WithBasicAuth("alice", "alicepw");

        (await Client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await Login("alicepw")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Login("newpassword")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private Task<HttpResponseMessage> Login(string password) =>
        Client.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/account/login").WithBasicAuth("alice", password));
}

public class When_running_the_broken_access_control_exercise : ExerciseTest
{
    [Fact]
    public async Task Bad_v1_shows_all_invoices_to_a_developer()
    {
        var invoices = await Invoices("/invoice/v1", "bob", "bobpw");

        invoices.Select(i => i.User).Distinct().Count().ShouldBeGreaterThan(1);
    }

    [Fact]
    public async Task Better_v2_denies_a_developer()
    {
        var response = await Get("/invoice/v2", "bob", "bobpw");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Better_v2_still_shows_invoices_of_other_users()
    {
        var invoices = await Invoices("/invoice/v2", "Fatima", "fatimapw");

        invoices.ShouldContain(i => i.User != "Fatima");
    }

    [Fact]
    public async Task Good_v3_only_shows_own_invoices()
    {
        var invoices = await Invoices("/invoice/v3", "Fatima", "fatimapw");

        invoices.ShouldNotBeEmpty();
        invoices.ShouldAllBe(i => i.User == "Fatima");
    }

    private async Task<Invoice[]> Invoices(string url, string username, string password)
    {
        var response = await Get(url, username, password);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<Invoice[]>())!;
    }

    private record Invoice(string User, string InvoiceNumber);
}

public class When_running_the_over_posting_exercise : ExerciseTest
{
    private Users Users => Server.Services.GetRequiredService<Database>().Users;

    [Fact]
    public async Task Bad_v1_lets_a_user_become_admin()
    {
        await Client.PostAsJsonAsync("/overposting/updatenamev1", new { Id = 1, name = "God mode!", roles = new[] { "developer", "admin" } });

        (await Users.FindById(1))!.Roles.ShouldBe(["developer", "admin"]);
    }

    [Fact]
    public async Task Bad_v1_accepts_an_empty_name()
    {
        await Client.PostAsJsonAsync("/overposting/updatenamev1", new { Id = 1, name = "" });

        (await Users.FindById(1))!.Name.ShouldBeEmpty();
    }

    [Fact]
    public async Task Bad_v1_creates_a_new_admin()
    {
        await Client.PostAsJsonAsync("/overposting/updatenamev1", new { name = "New admin", roles = new[] { "admin" } });

        (await Users.FindByName("New admin"))!.Roles.ShouldBe(["admin"]);
    }

    [Fact]
    public async Task Fixed_v2_ignores_additional_fields()
    {
        var response = await Client.PostAsJsonAsync("/overposting/updatenamev2", new { id = 1, name = "Alice Cooper", roles = new[] { "admin" } });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var user = (await Users.FindById(1))!;
        user.Name.ShouldBe("Alice Cooper");
        user.Roles.ShouldBe(["developer"]);
    }

    [Theory]
    [InlineData(1, "", HttpStatusCode.BadRequest)]
    [InlineData(0, "New user", HttpStatusCode.NotFound)]
    public async Task Fixed_v2_rejects_invalid_requests(int id, string name, HttpStatusCode expected)
    {
        var response = await Client.PostAsJsonAsync("/overposting/updatenamev2", new { id, name });

        response.StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task Fixed_v3_only_updates_the_name()
    {
        var response = await Client.PostAsJsonAsync("/overposting/updatenamev3", new { Id = 1, name = "Alicia", roles = new[] { "admin" } });

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var user = (await Users.FindById(1))!;
        user.Name.ShouldBe("Alicia");
        user.Roles.ShouldBe(["developer"]);
    }
}

public class When_running_the_sql_injection_exercise : ExerciseTest
{
    [Theory]
    [InlineData("' OR 1=1 --")]
    [InlineData("' OR 1=1; DROP TABLE users --")]
    public async Task Bad_lets_an_attacker_log_in_without_a_password(string name)
    {
        var response = await Client.PostAsJsonAsync("/sqlinjection/bad", new { name, password = "123456" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("logged in");
    }

    [Theory]
    [InlineData("/sqlinjection/better")]
    [InlineData("/sqlinjection/good")]
    public async Task Fixed_endpoints_reject_the_injection(string url)
    {
        var response = await Client.PostAsJsonAsync(url, new { name = "' OR 1=1 --", password = "123456" });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Good_validates_the_input()
    {
        var response = await Client.PostAsJsonAsync("/sqlinjection/good", new { name = "", password = "" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}

public class When_running_the_xxe_exercise : ExerciseTest
{
    private const string Secret = "content of a file on the server";

    [Fact]
    public async Task Bad_discloses_a_file_on_the_server()
    {
        var response = await PostAttack("/xxe/bad");

        (await response.Content.ReadAsStringAsync()).ShouldContain(Secret);
    }

    [Fact]
    public async Task Good_does_not_disclose_the_file()
    {
        var response = await PostAttack("/xxe/good/");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(Secret);
    }

    private async Task<HttpResponseMessage> PostAttack(string url)
    {
        var file = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(file, Secret);
            return await PostXml(url, $"""
                <!DOCTYPE data [
                        <!ENTITY file SYSTEM "{new Uri(file).AbsoluteUri}">
                        ]>
                <user>&file;</user>
                """);
        }
        finally
        {
            File.Delete(file);
        }
    }
}

public class When_running_the_ddos_exercise : ExerciseTest
{
    [Theory]
    [InlineData("/ddos/bad", false)]
    [InlineData("/ddos/better", true)]
    [InlineData("/ddos/good", true)]
    public void Only_the_bad_endpoint_has_no_rate_limit(string route, bool rateLimited)
    {
        var endpoint = Server.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>().Single(e => e.RoutePattern.RawText == route);

        (endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>() != null).ShouldBe(rateLimited);
    }

    [Fact]
    public async Task Excess_requests_are_rejected_by_the_rate_limiter()
    {
        // The limiter allows 100 requests per 5 seconds and queues another 25
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var requests = Enumerable.Range(0, 150)
            .Select(i => Client.PostAsync($"/ddos/good?id={i}", null, cancel.Token)).ToList();

        // Rejections come back first: accepted requests take at least 5 seconds
        var first = await await Task.WhenAny(requests);

        first.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        await cancel.CancelAsync();
        await Task.WhenAll(requests).ContinueWith(_ => { }, TaskScheduler.Default);
    }

    [Fact]
    public async Task Bad_and_better_block_the_thread()
    {
        await Task.WhenAll(
            Task.Run(() => TimeUntilThreadIsReleased(DDoS.Endpoints.Bad).ShouldBeGreaterThan(TimeSpan.FromSeconds(4))),
            Task.Run(() => TimeUntilThreadIsReleased(DDoS.Endpoints.Better).ShouldBeGreaterThan(TimeSpan.FromSeconds(4))));
    }

    [Fact]
    public void Good_releases_the_thread()
    {
        TimeUntilThreadIsReleased(DDoS.Endpoints.Good).ShouldBeLessThan(TimeSpan.FromSeconds(4));
    }

    private static TimeSpan TimeUntilThreadIsReleased(Func<string, Task> endpoint)
    {
        var stopwatch = Stopwatch.StartNew();
        _ = endpoint("test"); // Deliberately not awaited: only the synchronous part matters
        return stopwatch.Elapsed;
    }
}

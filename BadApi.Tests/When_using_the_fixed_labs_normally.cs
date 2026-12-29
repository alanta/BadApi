using System.Net;
using System.Net.Http.Json;
using Shouldly;
namespace BadApi.Tests;

public class When_using_the_fixed_labs_normally : ExerciseTest
{
    [Theory]
    [InlineData("/sqlinjection/better")]
    [InlineData("/sqlinjection/good")]
    public async Task Sql_login_accepts_the_right_password_only(string url)
    {
        var ok = await Client.PostAsJsonAsync(url, new { name = "alice", password = "alicepw" });
        ok.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ok.Content.ReadAsStringAsync()).ShouldBe("User alice logged in.");
        (await Client.PostAsJsonAsync(url, new { name = "alice", password = "wrong" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Xxe_good_accepts_valid_xml()
    {
        var response = await PostXml("/xxe/good", "<user>bob</user>");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("The user is: bob");
    }

    [Fact]
    public async Task Invoice_v2_only_returns_own_invoice()
    {
        (await Get("/invoice/v2/INV002", "Fatima", "fatimapw")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Get("/invoice/v2/INV001", "Fatima", "fatimapw")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}

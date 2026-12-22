using System.Net;

namespace FicsitTogether.IntegrationTests;

public class UserTests
{
    private static TestApp App => TestEnvironment.App;

    [Test]
    public async Task The_first_request_makes_an_account_with_a_root_directory()
    {
        var pioneer = App.NewPioneer();

        var user = await pioneer.GetJsonAsync("/api/users/me");
        var root = await pioneer.GetJsonAsync("/api/directories/root");

        user.Text("username").ShouldBe(pioneer.Username);
        user.GetProperty("created_at").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        user.EnumerateObject().Select(property => property.Name).ShouldBe(["id", "username", "root_directory", "created_at"], ignoreOrder: true);
        root.GetProperty("subDirectories").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task Many_first_requests_at_once_make_one_account()
    {
        var pioneer = App.NewPioneer();

        var ids = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => pioneer.IdAsync()));

        ids.Distinct().Count().ShouldBe(1);
        (await TestEnvironment.QueryAsync<long>(App.Database, $"SELECT COUNT(*) FROM directories WHERE owner = '{ids[0]}'")).ShouldBe(1);
    }

    [Test]
    public async Task A_login_can_not_take_the_username_of_someone_else()
    {
        var pioneer = App.NewPioneer();
        await pioneer.IdAsync();
        var other = new Pioneer(App, pioneer.Username, TestApp.Token($"auth0|{Guid.NewGuid()}", pioneer.Username));

        await other.GetAsync("/api/users/me").ShouldBeAsync(HttpStatusCode.InternalServerError);

        (await TestEnvironment.QueryAsync<long>(App.Database, $"SELECT COUNT(*) FROM users WHERE username = '{pioneer.Username}'")).ShouldBe(1);
    }

    [Test]
    public async Task Without_a_username_someone_gets_one()
    {
        var pioneer = new Pioneer(App, "", TestApp.Token($"auth0|{Guid.NewGuid()}"));

        (await pioneer.GetJsonAsync("/api/users/me")).Text("username")!.ShouldStartWith("user_");
    }

    [Test]
    public async Task Deleting_an_account_removes_everything()
    {
        var pioneer = App.NewPioneer();
        var friend = App.NewPioneer();
        var directory = await pioneer.CreateDirectoryAsync(await pioneer.CreateDirectoryAsync());
        await pioneer.CreateProjectAsync(directory);
        await friend.IdAsync();
        await pioneer.ShareAsync(directory, friend).ShouldBeAsync(HttpStatusCode.OK);
        var id = await pioneer.IdAsync();

        await pioneer.DeleteAsync("/api/users/me").ShouldBeAsync(HttpStatusCode.NoContent);

        App.Auth0.Deleted.ShouldContain($"auth0|{pioneer.Username}");
        (await TestEnvironment.QueryAsync<long>(App.Database, $"SELECT COUNT(*) FROM users WHERE id = '{id}'")).ShouldBe(0);
        (await TestEnvironment.QueryAsync<long>(App.Database, $"SELECT COUNT(*) FROM directories WHERE owner = '{id}'")).ShouldBe(0);
        (await TestEnvironment.QueryAsync<long>(App.Database, $"SELECT COUNT(*) FROM projects WHERE parent_directory = '{directory}'")).ShouldBe(0);
        (await friend.GetJsonAsync("/api/directories/shared")).GetArrayLength().ShouldBe(0);
    }
}

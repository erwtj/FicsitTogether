using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FicsitTogether.Core.Charts;
using FicsitTogether.Core.Common;
using FicsitTogether.Core.Projects;
using FicsitTogether.Database.Entities;
using FicsitTogether.Database.Repositories;
using FicsitTogether.DtoLib;
using FicsitTogether.UnitTests.Charts;
using Microsoft.Extensions.Logging.Abstractions;

namespace FicsitTogether.UnitTests.Projects;

public class CreateProjectTests
{
    private readonly User _user = TestUser.Create();
    private readonly IDirectoryRepository _directories = Substitute.For<IDirectoryRepository>();
    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private ProjectDirectory _directory = null!;
    private Project? _saved;

    [SetUp]
    public void SetUp()
    {
        _directory = _user.Directory();
        _directories.GetAsync(_directory.Id, Arg.Any<CancellationToken>()).Returns(_directory);
        _projects.CreateAsync(Arg.Do<Project>(project => _saved = project), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
    }

    private ProjectLimits ProjectLimits => new(_directories, _projects);

    private Task<ProjectDto> CreateAsync(Guid directoryId) =>
        new CreateProjectHandler(_projects, ProjectLimits, _user.AsCurrent(), NullLogger<CreateProjectHandler>.Instance)
            .Handle(new CreateProjectCommand(directoryId, "Iron", "Plates"), CancellationToken.None);

    private Task<ProjectDto> UploadAsync(Guid directoryId, JsonObject chart)
    {
        var file = new JsonObject { ["name"] = "Iron", ["description"] = "Plates", ["chart"] = chart };
        return new UploadProjectHandler(_projects, ProjectLimits, new ChartSanitizer(), _user.AsCurrent(), NullLogger<UploadProjectHandler>.Instance)
            .Handle(new UploadProjectCommand(directoryId, Encoding.UTF8.GetBytes(file.ToJsonString())), CancellationToken.None);
    }

    [Test]
    public async Task A_new_project_has_an_empty_chart()
    {
        var project = await CreateAsync(_directory.Id);

        project.ShouldBe(new ProjectDto(_saved!.Id, _directory.Id, "Iron", "Plates", false));
        _saved.Chart.GetRawText().ShouldBe("""{"nodes":[],"edges":[]}""");
    }

    [Test]
    public async Task An_uploaded_chart_is_sanitized()
    {
        var chart = TestChart.Small();
        chart["nodes"]!.AsArray().Add(TestChart.Node(3, "unknown-node", []));

        await UploadAsync(_directory.Id, chart);

        JsonElement.DeepEquals(_saved!.Chart, TestChart.Small().ToElement()).ShouldBeTrue();
    }

    [Test]
    public async Task Projects_can_not_be_in_the_root_directory()
    {
        await Should.ThrowAsync<BadRequestException>(() => CreateAsync(_user.RootDirectoryId));
        await Should.ThrowAsync<BadRequestException>(() => UploadAsync(_user.RootDirectoryId, TestChart.Small()));
        _saved.ShouldBeNull();
    }

    [Test]
    public async Task The_number_in_a_directory_is_limited()
    {
        _projects.CountInDirectoryAsync(_directory.Id, Arg.Any<CancellationToken>()).Returns(Limits.MaxProjectsPerDirectory);

        (await Should.ThrowAsync<BadRequestException>(() => CreateAsync(_directory.Id))).Message.ShouldBe("Maximum of 20 projects per directory reached.");
        await Should.ThrowAsync<BadRequestException>(() => UploadAsync(_directory.Id, TestChart.Small()));
    }

    [Test]
    public async Task The_total_of_the_owner_is_limited()
    {
        _projects.CountOwnedByAsync(_user.Id, Arg.Any<CancellationToken>()).Returns(Limits.MaxProjectsPerUser);

        (await Should.ThrowAsync<BadRequestException>(() => CreateAsync(_directory.Id))).Message.ShouldBe("Maximum of 200 total projects per user reached.");
    }
}

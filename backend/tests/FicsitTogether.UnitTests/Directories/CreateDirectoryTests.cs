using FicsitTogether.Core;
using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FicsitTogether.Core.Directories;
using FicsitTogether.Core.Entities;
using FluentValidation.TestHelper;
using Microsoft.Extensions.Logging.Abstractions;

namespace FicsitTogether.UnitTests.Directories;

public class CreateDirectoryTests
{
    private readonly User _owner = TestUser.Create();
    private readonly IDirectoryRepository _directories = Substitute.For<IDirectoryRepository>();
    private ProjectDirectory _parent = null!;

    [SetUp]
    public void SetUp()
    {
        _parent = _owner.Directory();
        SetPath([_parent]);
    }

    private void SetPath(IReadOnlyList<ProjectDirectory> path) =>
        _directories.GetAncestryAsync(_parent.Id, Arg.Any<CancellationToken>()).Returns(new DirectoryAncestry(path));

    private Task<DirectoryDto> CreateAsync() =>
        new CreateDirectoryHandler(_directories, _owner.AsCurrent(), NullLogger<CreateDirectoryHandler>.Instance)
            .Handle(new CreateDirectoryCommand(_parent.Id, "Iron"), CancellationToken.None);

    [Test]
    public async Task It_belongs_to_the_owner_of_the_parent()
    {
        var created = await CreateAsync();

        created.ShouldBe(new DirectoryDto(created.Id, "Iron", _owner.Id.ToString(), _parent.Id, false));
        await _directories.Received(1).CreateAsync(
            Arg.Is<ProjectDirectory>(directory => directory.Id == created.Id && directory.OwnerId == _owner.Id && directory.ParentDirectoryId == _parent.Id),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_depth_is_limited()
    {
        SetPath([_parent, .. Enumerable.Range(0, Limits.MaxDirectoryDepth).Select(_ => _owner.Directory())]);

        (await Should.ThrowAsync<BadRequestException>(CreateAsync)).Message.ShouldBe("Maximum directory depth of 8 reached.");
    }

    [Test]
    public async Task The_number_in_a_directory_is_limited()
    {
        _directories.CountChildrenAsync(_parent.Id, Arg.Any<CancellationToken>()).Returns(Limits.MaxDirectoriesPerDirectory);

        (await Should.ThrowAsync<BadRequestException>(CreateAsync)).Message.ShouldBe("Maximum of 10 directories per directory reached.");
    }

    [Test]
    public async Task The_total_of_the_owner_is_limited()
    {
        _directories.CountOwnedByAsync(_owner.Id, Arg.Any<CancellationToken>()).Returns(Limits.MaxDirectoriesPerUser);

        (await Should.ThrowAsync<BadRequestException>(CreateAsync)).Message.ShouldBe("Maximum of 50 total directories per user reached.");
    }

    [Test]
    public void The_input_is_validated()
    {
        var validator = new CreateDirectoryValidator();

        validator.TestValidate(new CreateDirectoryCommand(Guid.NewGuid(), new string('a', 35))).ShouldNotHaveAnyValidationErrors();
        validator.TestValidate(new CreateDirectoryCommand(Guid.Empty, "a")).ShouldHaveValidationErrorFor(c => c.DirectoryId).WithErrorMessage("Invalid UUID format");
        validator.TestValidate(new CreateDirectoryCommand(Guid.NewGuid(), null)).ShouldHaveValidationErrorFor(c => c.Name).WithErrorMessage("Directory name is required").Only();
        validator.TestValidate(new CreateDirectoryCommand(Guid.NewGuid(), new string('a', 36))).ShouldHaveValidationErrorFor(c => c.Name).WithErrorMessage("Directory name must be at most 35 characters");
    }
}

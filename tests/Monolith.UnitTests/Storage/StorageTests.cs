using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Monolith.Application.Abstractions.Storage;
using Monolith.Application.Common.Settings;
using Monolith.Application.Features.Media;
using Monolith.Domain.Constants;
using Monolith.Domain.Enums;
using Monolith.Infrastructure.Storage;
using Monolith.UnitTests.Support;

namespace Monolith.UnitTests.Storage;

internal static class StorageTestData
{
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    public static StorageSettings Settings(string root) => new()
    {
        Local = new LocalStorageSettings { RootPath = root, RequestPath = "/media", CacheSeconds = 60 },
        Categories = new()
        {
            [MediaCategory.Image] = new MediaCategoryRule { MaxSizeBytes = 1024, AllowedExtensions = [".png", ".jpg"] },
            [MediaCategory.Document] = new MediaCategoryRule { MaxSizeBytes = 2048, AllowedExtensions = [".pdf"] }
        }
    };
}

public class MediaUploadPolicyTests
{
    private readonly MediaUploadPolicy _sut = new(Options.Create(StorageTestData.Settings("unused")));

    [Fact]
    public void Plan_accepts_allowed_type_and_generates_the_stored_name()
    {
        var plan = _sut.Plan(MediaCategory.Image, "My Holiday.PNG", "image/png");

        Assert.True(plan.IsSuccess);
        Assert.EndsWith(".png", plan.Value.StoredFileName);
        Assert.DoesNotContain("Holiday", plan.Value.StoredFileName);
    }

    [Fact]
    public void Plan_ignores_content_type_parameters() =>
        Assert.True(_sut.Plan(MediaCategory.Image, "a.png", "image/png; charset=binary").IsSuccess);

    [Theory]
    [InlineData("script.exe")]
    [InlineData("noextension")]
    [InlineData("doc.pdf")] // allowed for Document, not for Image
    public void Plan_rejects_extensions_outside_the_category(string fileName) =>
        Assert.Equal(ErrorCodes.Storage.ExtensionNotAllowed, _sut.Plan(MediaCategory.Image, fileName, "image/png").Error.Code);

    [Fact]
    public void Plan_rejects_a_content_type_that_contradicts_the_extension() =>
        Assert.Equal(ErrorCodes.Storage.ContentTypeMismatch, _sut.Plan(MediaCategory.Image, "a.png", "image/jpeg").Error.Code);

    [Fact]
    public void Inspect_accepts_matching_signature_and_resets_position()
    {
        var plan = _sut.Plan(MediaCategory.Image, "a.png", "image/png").Value;
        using var stream = new MemoryStream(StorageTestData.Png);

        Assert.True(_sut.Inspect(plan, stream).IsSuccess);
        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public void Inspect_rejects_content_that_is_not_the_claimed_type()
    {
        var plan = _sut.Plan(MediaCategory.Image, "a.png", "image/png").Value;
        using var stream = new MemoryStream("<script>alert(1)</script>"u8.ToArray());

        Assert.Equal(ErrorCodes.Storage.ContentMismatch, _sut.Inspect(plan, stream).Error.Code);
    }

    [Fact]
    public void Inspect_rejects_empty_and_oversized_files()
    {
        var plan = _sut.Plan(MediaCategory.Image, "a.png", "image/png").Value;

        using var empty = new MemoryStream();
        Assert.Equal(ErrorCodes.Storage.EmptyFile, _sut.Inspect(plan, empty).Error.Code);

        using var big = new MemoryStream([.. StorageTestData.Png, .. new byte[2000]]);
        Assert.Equal(ErrorCodes.Storage.FileTooLarge, _sut.Inspect(plan, big).Error.Code);
    }

    [Fact]
    public void Storage_settings_validation()
    {
        Assert.True(StorageSettings.IsValid(StorageTestData.Settings("x")));

        var unknown = StorageTestData.Settings("x");
        unknown.Categories[MediaCategory.Image].AllowedExtensions = [".exe"];
        Assert.False(StorageSettings.IsValid(unknown));

        var missingCategory = StorageTestData.Settings("x");
        missingCategory.Categories.Remove(MediaCategory.Document);
        Assert.False(StorageSettings.IsValid(missingCategory));
    }
}

public sealed class LocalFileStorageServiceTests : IDisposable
{
    private sealed class TestEnvironment(string root) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Test";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private readonly string _root = Path.Combine(Path.GetTempPath(), "monolith-tests-" + Guid.NewGuid().ToString("N"));
    private readonly LocalFileStorageService _sut;

    public LocalFileStorageServiceTests() =>
        _sut = new LocalFileStorageService(
            Options.Create(StorageTestData.Settings(_root)),
            new TestEnvironment(_root),
            new FixedClock(new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc)));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private Task<Monolith.Domain.Results.Result<StoredFile>> Save(string name = "abc.png") =>
        _sut.SaveAsync(new FileSaveRequest(new MemoryStream(StorageTestData.Png), MediaCategory.Image, name, "image/png"), CancellationToken.None);

    [Fact]
    public async Task Save_writes_under_category_and_utc_date_and_returns_the_url()
    {
        var result = await Save();

        Assert.True(result.IsSuccess);
        Assert.Equal("image/2026/01/abc.png", result.Value.RelativePath);
        Assert.Equal("/media/image/2026/01/abc.png", result.Value.Url);
        Assert.Equal(StorageTestData.Png.Length, result.Value.SizeBytes);
        Assert.True(File.Exists(Path.Combine(_root, "image", "2026", "01", "abc.png")));
    }

    [Fact]
    public async Task Save_never_overwrites()
    {
        await Save();

        await Assert.ThrowsAsync<IOException>(() => Save());
    }

    [Theory]
    [InlineData("../evil.png")]
    [InlineData("sub/evil.png")]
    public async Task Save_rejects_names_that_contain_a_path(string name) =>
        Assert.Equal(ErrorCodes.Storage.InvalidPath, (await Save(name)).Error.Code);

    [Fact]
    public async Task Open_and_delete_round_trip()
    {
        var saved = (await Save()).Value;

        await using (var stream = (await _sut.OpenReadAsync(saved.RelativePath, CancellationToken.None)).Value)
            Assert.Equal(StorageTestData.Png.Length, stream.Length);

        Assert.True((await _sut.DeleteAsync(saved.RelativePath, CancellationToken.None)).IsSuccess);
        Assert.Equal(ErrorCodes.Storage.FileNotFound, (await _sut.OpenReadAsync(saved.RelativePath, CancellationToken.None)).Error.Code);
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("image/../../outside.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("")]
    public async Task Paths_escaping_the_root_are_rejected(string path)
    {
        Assert.Equal(ErrorCodes.Storage.InvalidPath, (await _sut.OpenReadAsync(path, CancellationToken.None)).Error.Code);
        Assert.Equal(ErrorCodes.Storage.InvalidPath, (await _sut.DeleteAsync(path, CancellationToken.None)).Error.Code);
    }
}

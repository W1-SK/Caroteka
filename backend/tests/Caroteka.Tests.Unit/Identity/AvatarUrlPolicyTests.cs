using Caroteka.Api.Features.Identity;
using Caroteka.Domain;
using Caroteka.Domain.Identity;

namespace Caroteka.Tests.Unit.Identity;

public class AvatarUrlPolicyTests
{
    public static TheoryData<string> Allowed => new()
    {
        "https://cdn.example.org/avatars/frodo.png",
        "HTTPS://cdn.example.org/a.png",
        "https://cdn.example.org:8443/a.png?size=64#top",
        "/avatars/frodo.png",
        "/",
    };

    public static TheoryData<string> Rejected => new()
    {
        "javascript:alert(1)",
        "JavaScript:alert(1)",
        "data:image/png;base64,iVBORw0KGgo=",
        "http://cdn.example.org/a.png",
        "ftp://cdn.example.org/a.png",
        "file:///etc/passwd",
        "vbscript:msgbox(1)",
        "https:cdn.example.org/a.png",
        "https:///a.png",
        "https://user:pass@cdn.example.org/a.png",
        "https://user@cdn.example.org/a.png",
        "//evil.example/a.png",
        "/\\evil.example/a.png",
        "\\\\evil.example\\a.png",
        "https://cdn.example.org\\@evil.example/a.png",
        "/avatars/\nframe.png",
        "/avatars/\u0000.png",
        "avatars/frodo.png",
        "cdn.example.org/a.png",
    };

    [Theory]
    [MemberData(nameof(Allowed))]
    public void Accepts_https_urls_and_root_relative_paths(string value)
    {
        AvatarUrlPolicy.IsAllowed(value).ShouldBeTrue();
        CreateUser(value).AvatarUrl.ShouldBe(value);
        new RegisterRequestValidator().Validate(Request(value)).IsValid.ShouldBeTrue();
    }

    [Theory]
    [MemberData(nameof(Rejected))]
    public void Rejects_other_schemes_protocol_relative_and_malformed_values(string value)
    {
        AvatarUrlPolicy.IsAllowed(value).ShouldBeFalse();
        Should.Throw<DomainException>(() => CreateUser(value));

        var result = new RegisterRequestValidator().Validate(Request(value));
        result.Errors.ShouldContain(error => error.PropertyName == nameof(RegisterRequest.AvatarUrl));
    }

    [Fact]
    public void Surrounding_whitespace_is_trimmed_before_the_check()
    {
        CreateUser("  https://cdn.example.org/a.png ").AvatarUrl.ShouldBe("https://cdn.example.org/a.png");
        new RegisterRequestValidator().Validate(Request(" /a.png ")).IsValid.ShouldBeTrue();
    }

    private static User CreateUser(string avatarUrl) =>
        User.Create("frodo@shire.test", "Frodo", "hash", DateTimeOffset.UnixEpoch, avatarUrl);

    private static RegisterRequest Request(string avatarUrl) =>
        new("frodo@shire.test", "Frodo", "CorrectHorseBattery99!", "CorrectHorseBattery99!", avatarUrl);
}

namespace Cirreum.Cors;

public sealed class CorsOriginTests {

	[Theory]
	[InlineData("https://app.example.com")]
	[InlineData("https://app.example.com:8443")]
	[InlineData("https://*.example.com")]
	[InlineData("https://*.example.com:8443")]
	[InlineData("https://localhost:7065")]
	[InlineData("https://127.0.0.1:7065")]
	[InlineData("https://[::1]:7065")]
	[InlineData("*")]
	public void A_valid_origin_is_unchanged(string origin) {
		CorsOrigin.Normalize(origin, "Default").Should().Be(origin);
	}

	[Theory]
	[InlineData("https://app.example.com/", "https://app.example.com")]
	[InlineData("  https://app.example.com ", "https://app.example.com")]
	[InlineData("HTTPS://app.example.com", "https://app.example.com")]
	[InlineData("HTTPS://*.example.com/", "https://*.example.com")]
	[InlineData(" * ", "*")]
	public void Spaces_a_trailing_slash_and_the_case_of_the_scheme_are_tidied(string origin, string expected) {
		CorsOrigin.Normalize(origin, "Default").Should().Be(expected);
	}

	[Theory]
	[InlineData("http://app.example.com")]
	[InlineData("HTTP://app.example.com")]
	[InlineData("http://localhost:5000")]
	[InlineData("app.example.com")]
	[InlineData("localhost:7065")]
	[InlineData("//app.example.com")]
	[InlineData("ftp://app.example.com")]
	[InlineData("https://app.example.com/portal")]
	[InlineData("https://app.example.com//")]
	[InlineData("https://app.example.com?x=1")]
	[InlineData("https://app.example.com#top")]
	[InlineData("https://user@app.example.com")]
	[InlineData("https://")]
	[InlineData("https://*")]
	[InlineData("https://*.")]
	[InlineData("https://app.*.example.com")]
	[InlineData("https://*.*.example.com")]
	[InlineData("https://*example.com")]
	[InlineData("*.example.com")]
	[InlineData("https://app.example.com, https://b.example.com")]
	[InlineData("")]
	[InlineData(" ")]
	[InlineData(null)]
	public void An_origin_that_can_never_match_is_rejected_by_name(string? origin) {
		var act = () => CorsOrigin.Normalize(origin, "partners");

		act.Should().Throw<InvalidOperationException>().WithMessage($"*'{origin?.Trim()}'*'partners'*");
	}

}

namespace TaskManagerLE.IntegrationTests;

// For the login and register tests, which check whether the POST signed the user in.
public static class SignInCookieExtensions
{
    // The cookie SignInManager sets; IdentityConstants.ApplicationScheme is "Identity.Application".
    private const string SignInCookie = ".AspNetCore.Identity.Application";

    public static bool SetsSignInCookie(this HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? cookies)
        && cookies.Any(c => c.StartsWith($"{SignInCookie}="));
}

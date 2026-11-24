using System.Text.RegularExpressions;

namespace TaskManagerLE.IntegrationTests;

// POST actions have [ValidateAntiForgeryToken], so a test POST needs what a real browser sends:
// the antiforgery cookie plus the matching hidden form field. The client keeps cookies between
// requests, so fetching a page first sets the cookie and gives us the field's value.
// The token is tied to who is signed in, so it must come from a page the same client can open:
// PostFormAsync for signed-in clients, PostFormSignedOutAsync for anonymous ones.
public static partial class AntiforgeryHelper
{
    private const string FieldName = "__RequestVerificationToken";

    // Signed-in clients (factory.CreateClientFor). /Project always has forms (e.g. the create modal),
    // so it always has a token.
    public static Task<HttpResponseMessage> PostFormAsync(
        this HttpClient client, string url, Dictionary<string, string> fields) =>
        client.PostFormWithTokenFromAsync("/Project", url, fields);

    // Anonymous clients (factory.CreateClient), for the Account pages: /Project would just redirect
    // to the login page, so take the token from the login form instead.
    public static Task<HttpResponseMessage> PostFormSignedOutAsync(
        this HttpClient client, string url, Dictionary<string, string> fields) =>
        client.PostFormWithTokenFromAsync("/Account/Login", url, fields);

    private static async Task<HttpResponseMessage> PostFormWithTokenFromAsync(
        this HttpClient client, string tokenPage, string url, Dictionary<string, string> fields)
    {
        string html = await client.GetStringAsync(tokenPage);
        Match match = TokenInputRegex().Match(html);
        if (!match.Success)
            throw new InvalidOperationException($"No {FieldName} found on {tokenPage}.");

        fields[FieldName] = match.Groups[1].Value;
        return await client.PostAsync(url, new FormUrlEncodedContent(fields));
    }

    // Matches the input the Razor tag helper renders: <input name="__RequestVerificationToken" type="hidden" value="...">
    [GeneratedRegex(@"name=""__RequestVerificationToken"" type=""hidden"" value=""([^""]+)""")]
    private static partial Regex TokenInputRegex();
}

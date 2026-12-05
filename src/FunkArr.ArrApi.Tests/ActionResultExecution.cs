using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Routing;

namespace FunkArr.ArrApi.Tests;

internal static class ActionResultExecution
{
    internal static async Task<(string ContentType, string Body)> Execute(IActionResult result)
    {
        var http = new DefaultHttpContext();
        await using var body = new MemoryStream();
        http.Response.Body = body;

        await result.ExecuteResultAsync(new ActionContext(http, new RouteData(), new ActionDescriptor()));

        body.Position = 0;
        using var reader = new StreamReader(body);
        return (http.Response.ContentType!, await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
    }
}

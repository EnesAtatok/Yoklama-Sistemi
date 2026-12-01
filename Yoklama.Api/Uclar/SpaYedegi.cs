namespace Yoklama.Api.Uclar;

internal static class SpaYedegi
{
    /// <summary>
    /// Yayında panel (Vite derlemesi) wwwroot'tan sunulur. Eşleşmeyen GET istekleri index.html'e düşer
    /// (React Router yolları). /api, /hub ve /swagger altındaki eşleşmeyen yollar ise ProblemDetails 404 alır.
    /// </summary>
    public static IEndpointRouteBuilder MapSpaYedegi(this IEndpointRouteBuilder app)
    {
        app.MapFallback(async ctx =>
        {
            var yol = ctx.Request.Path;
            var apiYolu = yol.StartsWithSegments("/api") || yol.StartsWithSegments("/hub") || yol.StartsWithSegments("/swagger");
            var index = ctx.RequestServices.GetRequiredService<IWebHostEnvironment>().WebRootFileProvider.GetFileInfo("index.html");

            if (apiYolu || !HttpMethods.IsGet(ctx.Request.Method) || !index.Exists)
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound; // gövdeyi UseStatusCodePages yazar
                return;
            }

            ctx.Response.ContentType = "text/html; charset=utf-8";
            ctx.Response.Headers.CacheControl = "no-cache";
            await ctx.Response.SendFileAsync(index);
        }).ExcludeFromDescription();

        return app;
    }
}

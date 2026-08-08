using System.IO.Compression;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HossamFullAuth.Filters;

public sealed class CompressAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var acceptEncoding = context.HttpContext.Request.Headers["Accept-Encoding"].ToString();
        var response = context.HttpContext.Response;

        if (acceptEncoding.Contains("gzip", StringComparison.OrdinalIgnoreCase))
        {
            response.Headers["Content-Encoding"] = "gzip";
            response.Body = new GZipStream(response.Body, CompressionMode.Compress);
        }
        else if (acceptEncoding.Contains("deflate", StringComparison.OrdinalIgnoreCase))
        {
            response.Headers["Content-Encoding"] = "deflate";
            response.Body = new DeflateStream(response.Body, CompressionMode.Compress);
        }

        base.OnActionExecuting(context);
    }
}

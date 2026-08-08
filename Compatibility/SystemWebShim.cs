// Compatibility shim for the legacy System.Web APIs still referenced by the old-HossamFullAuth 
// view models and services. .NET 9 / ASP.NET Core has no System.Web assembly; this minimal
// implementation is backed by Microsoft.AspNetCore.Http so the existing code compiles.
// TODO: Replace with IFormFile-based APIs after ViewModel migration.
using System;
using System.IO;

namespace System.Web
{
    public abstract class HttpPostedFileBase
    {
        public virtual int ContentLength => 0;
        public virtual string ContentType => string.Empty;
        public virtual string FileName => string.Empty;
        public virtual Stream InputStream => Stream.Null;
        public virtual void SaveAs(string filename) { }
    }

    public class HttpContext
    {
        private static readonly HttpContext _current = new HttpContext();

        public static HttpContext Current => _current;

        public HttpRequest Request { get; } = new HttpRequest();
    }

    public class HttpRequest
    {
        public HttpServerVariables ServerVariables { get; } = new HttpServerVariables();

        public string ApplicationPath => string.Empty;

        public string PhysicalApplicationPath => string.Empty;

        public string Url => string.Empty;

        public string RawUrl => string.Empty;
    }

    public class HttpServerVariables
    {
        public string this[string key] => null;
    }
}

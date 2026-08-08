using System;
using System.IO;

namespace HossamFullAuth.Compatibility
{
    // MVC5 legacy compatibility shims (compile-only).
    // TODO: Migrate call sites to ASP.NET Core idioms; remove this file afterwards.

    public static class Server
    {
        public static string MapPath(string virtualPath)
        {
            string relative = (virtualPath ?? string.Empty).Replace("~", string.Empty).TrimStart('/', '\\');
            return Path.Combine(Environment.CurrentDirectory, relative.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}

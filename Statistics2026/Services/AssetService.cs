using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;

namespace Statistics2026.Services
{
    [Route( "/Statistics2026/Asset", "GET", Summary = "Serves embedded plugin web assets with ETag caching" )]
    public class GetPluginAsset : IReturn<Stream>
    {
        [ApiMember( Name = "File", Description = "Relative filename inside the Web folder (e.g., main.js or styles.css)", IsRequired = true, DataType = "string", ParameterType = "query" )]
        public string File { get; set; } = string.Empty;
    }

    public class AssetService : IService, IRequiresRequest
    {
        private readonly IHttpResultFactory _resultFactory;

        public IRequest Request { get; set; } = null!;

        public AssetService( IHttpResultFactory resultFactory )
        {
            _resultFactory = resultFactory;
        }

        public object Get( GetPluginAsset request )
        {
            if( string.IsNullOrWhiteSpace( request.File ) )
            {
                Request.Response.StatusCode = (int)HttpStatusCode.BadRequest;
                return _resultFactory.GetResult( Request, Stream.Null, "text/plain" );
            }

            // Prevent path traversal and normalize folder separators to embedded resource dots
            string sanitizedFile = request.File.Replace( '\\', '/' ).TrimStart( '/' );
            if( sanitizedFile.Contains( ".." ) )
            {
                Request.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                return _resultFactory.GetResult( Request, Stream.Null, "text/plain" );
            }

            Assembly assembly = GetType().Assembly;
            string version = assembly.GetName().Version?.ToString() ?? "1.0.0.0";
            string etag = $"\"{version}\"";

            // Return 304 Not Modified if the browser already has the current assembly version
            string? ifNoneMatch = Request.Headers[ "If-None-Match" ];
            if( !string.IsNullOrEmpty( ifNoneMatch ) && string.Equals( ifNoneMatch, etag, StringComparison.Ordinal ) )
            {
                Request.Response.StatusCode = (int)HttpStatusCode.NotModified;
                Request.Response.AddHeader( "Cache-Control", "no-cache, must-revalidate" );
                Request.Response.AddHeader( "ETag", etag );
                return _resultFactory.GetResult( Request, Stream.Null, "text/plain" );
            }

            // Maps "subfolder/script.js" -> "Statistics2026.Web.subfolder.script.js"
            string resourceSuffix = sanitizedFile.Replace( '/', '.' );
            string resourcePath = $"{assembly.GetName().Name}.Web.{resourceSuffix}";

            Stream? stream = assembly.GetManifestResourceStream( resourcePath );
            if( stream == null )
            {
                Request.Response.StatusCode = (int)HttpStatusCode.NotFound;
                return _resultFactory.GetResult( Request, Stream.Null, "text/plain" );
            }

            var headers = new Dictionary<string, string>
            {
                { "Cache-Control", "no-cache, must-revalidate" },
                { "ETag", etag }
            };

            return _resultFactory.GetResult( Request, stream, GetContentType( sanitizedFile ), headers );
        }

        private static string GetContentType( string fileName )
        {
            string extension = Path.GetExtension( fileName ).ToLowerInvariant();
            switch( extension )
            {
                case ".js":
                    return "application/javascript; charset=utf-8";
                case ".css":
                    return "text/css; charset=utf-8";
                case ".png":
                    return "image/png";
                case ".svg":
                    return "image/svg+xml";
                case ".json":
                    return "application/json; charset=utf-8";
                default:
                    return "application/octet-stream";
            }
        }
    }
}

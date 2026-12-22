using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Cryptography;
using System.Text;

namespace redil_backend.Middlewares
{
    public class ApiKeyFilter : IAsyncActionFilter
    {
        private const string ApiKeyHeader = "api-key";
        private readonly IConfiguration _config;

        public ApiKeyFilter(IConfiguration config) => _config = config;

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var hasAttribute = context.ActionDescriptor.EndpointMetadata
                .Any(m => m is ApiKeyAttribute);

            if (!hasAttribute)
            {
                await next();
                return;
            }

            if (!context.HttpContext.Request.Headers.TryGetValue(ApiKeyHeader, out var key)
                || !IsValidKey(key.ToString()))
            {
                context.Result = new UnauthorizedObjectResult("API Key inválida.");
                return;
            }

            await next();
        }

        private bool IsValidKey(string key)
        {
            // Without a configured key the endpoint stays closed
            var expected = _config["Admin:ApiKey"];
            if (string.IsNullOrWhiteSpace(expected))
            {
                return false;
            }

            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(expected));
        }
    }
}

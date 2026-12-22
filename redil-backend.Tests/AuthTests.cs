using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using redil_backend.Domain.Enums;
using redil_backend.Dtos.Auth;
using redil_backend.Services.Auth;

namespace redil_backend.Tests
{
    public class AuthTests(ApiFixture api) : IClassFixture<ApiFixture>
    {
        private async Task<HttpStatusCode> Login(string email, string password, string ip = "10.0.0.1")
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/login")
            {
                Content = JsonContent.Create(new AuthLoginDto(email, password))
            };
            request.Headers.Add("X-Real-IP", ip);
            return (await api.Anonymous().SendAsync(request)).StatusCode;
        }

        private async Task Fail(string email, int times)
        {
            for (var i = 0; i < times; i++)
            {
                Assert.Equal(HttpStatusCode.Unauthorized, await Login(email, "WrongPassword1_"));
            }
        }

        [Fact]
        public async Task Login_is_blocked_after_too_many_failures_only_for_that_email_and_ip()
        {
            var user = await api.AddUser(UserRole.Maestro);
            var other = await api.AddUser(UserRole.Maestro);
            await Fail(user.Email, LoginAttemptLimiter.MaxAttempts);

            Assert.Equal(HttpStatusCode.TooManyRequests, await Login(user.Email, ApiFixture.Password));
            Assert.Equal(HttpStatusCode.OK, await Login(user.Email, ApiFixture.Password, ip: "10.0.0.2"));
            Assert.Equal(HttpStatusCode.OK, await Login(other.Email, ApiFixture.Password));
        }

        [Fact]
        public async Task A_successful_login_resets_the_count()
        {
            var user = await api.AddUser(UserRole.Maestro);
            await Fail(user.Email, LoginAttemptLimiter.MaxAttempts - 1);
            Assert.Equal(HttpStatusCode.OK, await Login(user.Email, ApiFixture.Password));

            await Fail(user.Email, LoginAttemptLimiter.MaxAttempts);
        }

        [Fact]
        public async Task Registering_an_admin_requires_its_own_key()
        {
            const string email = "new-admin@example.com";

            async Task<HttpStatusCode> Register(string? key)
            {
                var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/register_admin")
                {
                    Content = JsonContent.Create(new AuthRegisterDto("Admin", email, ApiFixture.Password))
                };
                if (key != null)
                {
                    request.Headers.Add("api-key", key);
                }
                return (await api.Anonymous().SendAsync(request)).StatusCode;
            }

            Assert.Equal(HttpStatusCode.Unauthorized, await Register(null));
            Assert.Equal(HttpStatusCode.Unauthorized, await Register(ApiFixture.JwtSecret));
            Assert.False(await api.Db(db => db.Users.AnyAsync(u => u.Email == email)));

            Assert.Equal(HttpStatusCode.OK, await Register(ApiFixture.AdminApiKey));
            Assert.Equal((int)UserRole.Admin, await api.Db(db =>
                db.Users.Where(u => u.Email == email).Select(u => u.RoleId).SingleAsync()));
        }
    }
}

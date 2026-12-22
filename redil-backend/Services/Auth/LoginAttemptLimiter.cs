using Microsoft.Extensions.Caching.Memory;

namespace redil_backend.Services.Auth
{
    // Counts login attempts per email and IP, in memory: restarting the API clears them.
    // The email is part of the key so that people sharing an IP do not block each other.
    public class LoginAttemptLimiter
    {
        public const int MaxAttempts = 5;
        public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

        private sealed class Counter
        {
            public int Value;
        }

        private readonly MemoryCache _attempts = new(new MemoryCacheOptions { SizeLimit = 10_000 });
        private readonly object _lock = new();

        // Counts the attempt before checking the password, so parallel requests cannot skip the limit
        public bool TryStart(string email, string ip)
        {
            var key = Key(email, ip);

            lock (_lock)
            {
                if (!_attempts.TryGetValue(key, out Counter? counter) || counter == null)
                {
                    counter = new Counter();
                    _attempts.Set(key, counter, new MemoryCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = Window,
                        Size = 1
                    });
                }

                counter.Value++;
                return counter.Value <= MaxAttempts;
            }
        }

        public void Reset(string email, string ip) => _attempts.Remove(Key(email, ip));

        private static string Key(string email, string ip) => $"{email.Trim().ToLowerInvariant()}|{ip}";
    }
}

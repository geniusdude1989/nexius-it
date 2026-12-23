using System.Runtime.Versioning;
using Nexus.Agent.Communication;
using Nexus.Agent.Security;

namespace Nexus.Agent.Tests;

public class AgentBufferAndIdentityTests
{
    [Fact]
    public async Task OfflineTelemetryBuffer_EnqueuesPeeksDeletesAndCapsSize()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"nexus-buf-{Guid.NewGuid():N}.db");
        try
        {
            var buffer = new OfflineTelemetryBuffer(dbPath, maxItems: 3);

            for (var i = 1; i <= 5; i++)
            {
                await buffer.EnqueueAsync("/api/v1/agent/metrics/batch", $"{{\"seq\":{i}}}", Guid.NewGuid());
            }

            Assert.Equal(3, await buffer.CountAsync());

            var peeked = await buffer.PeekBatchAsync(10);
            Assert.Equal(3, peeked.Count);
            Assert.Contains("\"seq\":3", peeked[0].PayloadJson);

            await buffer.DeleteBatchAsync(peeked.Select(p => p.Id));
            Assert.Equal(0, await buffer.CountAsync());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public void AgentIdentityStore_CreatesValidCsr()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"nexus-id-{Guid.NewGuid():N}");
        try
        {
            var store = new AgentIdentityStore(dir);
            Assert.False(store.IsEnrolled);

            var (key, csrPem) = store.CreateKeyPairAndCsr("TEST-HOST-01");
            using (key)
            {
                Assert.Contains("BEGIN CERTIFICATE REQUEST", csrPem);
                Assert.Contains("END CERTIFICATE REQUEST", csrPem);
            }
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}

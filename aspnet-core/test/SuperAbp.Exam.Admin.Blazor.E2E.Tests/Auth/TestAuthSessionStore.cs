using System;
using System.Collections.Concurrent;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Auth;

public static class ExamE2EClaimTypes
{
    public const string SessionId = "exam_e2e_session_id";
}

public sealed class TestAuthSessionStore
{
    private readonly ConcurrentDictionary<string, TestAuthIdentity> _sessions = new(StringComparer.Ordinal);

    public string Register(TestAuthIdentity identity)
    {
        var sessionId = Guid.NewGuid().ToString("N");
        _sessions[sessionId] = identity;
        return sessionId;
    }

    public bool TryGet(string sessionId, out TestAuthIdentity? identity)
    {
        return _sessions.TryGetValue(sessionId, out identity);
    }
}

import { useState } from 'react';
import { ShieldCheck, Lock } from 'lucide-react';
import { api, storeTokens } from '../api/client';
import type { UserSummary } from '../types/nexus';

interface Props {
  onAuthenticated: (user: UserSummary) => void;
}

export function LoginView({ onAuthenticated }: Props) {
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [mfaChallenge, setMfaChallenge] = useState<string | null>(null);
  const [mfaCode, setMfaCode] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const handleLogin = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setLoading(true);
    try {
      const res = await api.login(username, password);
      if (res.requiresMfa && res.mfaChallengeToken) {
        setMfaChallenge(res.mfaChallengeToken);
      } else if (res.accessToken && res.refreshToken && res.user) {
        storeTokens(res.accessToken, res.refreshToken);
        onAuthenticated(res.user);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Authentication failed');
    } finally {
      setLoading(false);
    }
  };

  const handleMfa = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!mfaChallenge) return;
    setError(null);
    setLoading(true);
    try {
      const res = await api.verifyMfa(mfaChallenge, mfaCode);
      if (res.accessToken && res.refreshToken && res.user) {
        storeTokens(res.accessToken, res.refreshToken);
        onAuthenticated(res.user);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'MFA verification failed');
    } finally {
      setLoading(false);
    }
  };

  return (
    <div style={{ minHeight: '100vh', display: 'grid', placeItems: 'center', padding: 16 }}>
      <div className="card" style={{ width: '100%', maxWidth: 400, padding: 28 }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginBottom: 18 }}>
          <ShieldCheck size={28} color="var(--accent)" />
          <div>
            <h1 style={{ margin: 0, fontSize: 18 }}>NEXUS IT MANAGER</h1>
            <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Enterprise Infrastructure & Security</div>
          </div>
        </div>

        {error && (
          <div style={{ padding: 10, borderRadius: 8, background: 'rgba(220,38,38,0.12)', color: 'var(--crit)', fontSize: 13, marginBottom: 14 }}>
            {error}
          </div>
        )}

        {!mfaChallenge ? (
          <form onSubmit={handleLogin} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            <div>
              <label style={{ fontSize: 12, color: 'var(--text-muted)', display: 'block', marginBottom: 4 }}>Username</label>
              <input className="input" value={username} onChange={(e) => setUsername(e.target.value)} required autoFocus />
            </div>
            <div>
              <label style={{ fontSize: 12, color: 'var(--text-muted)', display: 'block', marginBottom: 4 }}>Password</label>
              <input className="input" type="password" value={password} onChange={(e) => setPassword(e.target.value)} required />
            </div>
            <button className="btn btn-primary" type="submit" disabled={loading} style={{ justifyContent: 'center', marginTop: 6 }}>
              <Lock size={15} /> {loading ? 'Signing in...' : 'Sign In'}
            </button>
          </form>
        ) : (
          <form onSubmit={handleMfa} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            <div style={{ fontSize: 13, color: 'var(--text-muted)' }}>Enter the 6-digit TOTP code from your authenticator app.</div>
            <input className="input" value={mfaCode} onChange={(e) => setMfaCode(e.target.value)} placeholder="000000" required autoFocus />
            <button className="btn btn-primary" type="submit" disabled={loading} style={{ justifyContent: 'center' }}>
              {loading ? 'Verifying...' : 'Verify MFA'}
            </button>
          </form>
        )}
      </div>
    </div>
  );
}

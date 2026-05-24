import React, { useState, useEffect, useRef } from 'react';
import { useKeycloak } from '@react-keycloak/web';

const AUTH_URL = process.env.REACT_APP_AUTH_URL || 'http://localhost:8090';

const today = () => new Date().toISOString().slice(0, 10);
const daysAgo = (n: number) => {
  const d = new Date();
  d.setDate(d.getDate() - n);
  return d.toISOString().slice(0, 10);
};

const ReportPage: React.FC = () => {
  const { keycloak, initialized } = useKeycloak();
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notReady, setNotReady] = useState<{ message: string; lastAvailableDate: string | null } | null>(null);
  const [cdnUrl, setCdnUrl] = useState<string | null>(null);
  const [sessionReady, setSessionReady] = useState(false);
  const sessionCreated = useRef(false);

  const [from, setFrom] = useState(daysAgo(30));
  const [to, setTo] = useState(daysAgo(1));

  useEffect(() => {
    if (!initialized || !keycloak.authenticated || sessionCreated.current) return;
    if (!keycloak.token || !keycloak.refreshToken) return;

    sessionCreated.current = true;

    fetch(`${AUTH_URL}/auth/test-session`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      credentials: 'include',
      body: JSON.stringify({
        accessToken: keycloak.token,
        refreshToken: keycloak.refreshToken,
        expiresIn: keycloak.tokenParsed?.exp
          ? keycloak.tokenParsed.exp - Math.floor(Date.now() / 1000)
          : 120,
        refreshExpiresIn: 1800,
      }),
    })
      .then(res => {
        if (res.ok) {
          setSessionReady(true);
        } else {
          setError('Ошибка создания сессии на bionicpro-auth');
        }
      })
      .catch(() => setError('bionicpro-auth недоступен'));
  }, [initialized, keycloak.authenticated, keycloak.token]);

  const requestReport = async () => {
    if (!from || !to || from > to) {
      setError('Некорректный период: дата начала должна быть раньше даты конца');
      return;
    }

    try {
      setLoading(true);
      setError(null);
      setNotReady(null);
      setCdnUrl(null);

      const response = await fetch(
        `${AUTH_URL}/api/reports?from=${from}&to=${to}`,
        { credentials: 'include' }
      );

      if (response.status === 401) {
        setError('Сессия истекла, войдите снова');
        setSessionReady(false);
        return;
      }

      if (!response.ok) {
        setError(`Ошибка сервера: ${response.status}`);
        return;
      }

      const data = await response.json();

      if (data.status === 'not_ready') {
        setNotReady({
          message: data.message ?? 'Данные ещё обрабатываются, попробуйте позже.',
          lastAvailableDate: data.last_available_date ?? null,
        });
        return;
      }

      if (data.status === 'ready' && data.cdn_url) {
        setCdnUrl(data.cdn_url);
      } else {
        setError('Неожиданный ответ от сервера');
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Произошла ошибка');
    } finally {
      setLoading(false);
    }
  };

  const handleLogout = () => {
    fetch(`${AUTH_URL}/auth/logout`, { method: 'POST', credentials: 'include' })
      .finally(() => keycloak.logout());
  };

  if (!initialized) {
    return <div>Loading...</div>;
  }

  if (!keycloak.authenticated) {
    return (
      <div className="flex flex-col items-center justify-center min-h-screen bg-gray-100">
        <button
          onClick={() => keycloak.login()}
          className="px-4 py-2 bg-blue-500 text-white rounded hover:bg-blue-600"
        >
          Login
        </button>
      </div>
    );
  }

  return (
    <div className="flex flex-col items-center justify-center min-h-screen bg-gray-100">
      <div className="p-8 bg-white rounded-lg shadow-md w-full max-w-md">
        <h1 className="text-2xl font-bold mb-6">Usage Reports</h1>

        {!sessionReady && (
          <div className="mb-4 text-gray-500 text-sm">Устанавливаем сессию...</div>
        )}

        <div className="mb-4 flex gap-3 items-end">
          <div className="flex flex-col flex-1">
            <label className="text-sm text-gray-600 mb-1">С</label>
            <input
              type="date"
              value={from}
              max={to}
              onChange={e => setFrom(e.target.value)}
              className="border rounded px-2 py-1 text-sm"
            />
          </div>
          <div className="flex flex-col flex-1">
            <label className="text-sm text-gray-600 mb-1">По</label>
            <input
              type="date"
              value={to}
              min={from}
              max={daysAgo(1)}
              onChange={e => setTo(e.target.value)}
              className="border rounded px-2 py-1 text-sm"
            />
          </div>
        </div>

        <div className="flex gap-2">
          <button
            onClick={requestReport}
            disabled={loading || !sessionReady}
            className={`flex-1 px-4 py-2 bg-blue-500 text-white rounded hover:bg-blue-600 ${
              (loading || !sessionReady) ? 'opacity-50 cursor-not-allowed' : ''
            }`}
          >
            {loading ? 'Формируем отчёт...' : 'Скачать отчёт'}
          </button>

          <button
            onClick={handleLogout}
            className="px-4 py-2 bg-gray-500 text-white rounded hover:bg-gray-600"
          >
            Выйти
          </button>
        </div>

        {notReady && (
          <div className="mt-4 p-4 bg-yellow-50 border border-yellow-300 text-yellow-800 rounded">
            <p className="font-medium">Данные ещё не готовы</p>
            <p className="text-sm mt-1">{notReady.message}</p>
            {notReady.lastAvailableDate && (
              <p className="text-sm mt-1">
                Последние доступные данные: <strong>{notReady.lastAvailableDate}</strong>
              </p>
            )}
          </div>
        )}

        {cdnUrl && (
          <div className="mt-4 p-4 bg-green-50 border border-green-300 rounded">
            <p className="text-green-800 font-medium mb-2">Отчёт готов!</p>
            <a
              href={cdnUrl}
              download
              className="inline-block px-4 py-2 bg-green-500 text-white rounded hover:bg-green-600 text-sm"
            >
              Скачать JSON
            </a>
          </div>
        )}

        {error && (
          <div className="mt-4 p-4 bg-red-100 text-red-700 rounded">
            {error}
          </div>
        )}
      </div>
    </div>
  );
};

export default ReportPage;

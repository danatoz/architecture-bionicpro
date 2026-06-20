import React, { useState, useEffect, useCallback } from 'react';

const AUTH_URL = process.env.REACT_APP_AUTH_URL || 'http://localhost:5000';
const API_URL = process.env.REACT_APP_API_URL || 'http://localhost:8000';

interface UserInfo {
  authenticated: boolean;
  username?: string;
  email?: string;
  roles?: string[];
}

interface ReportEntry {
  report_date: string;
  user_id: string;
  username: string;
  prosthetic_id: string;
  prosthetic_type: string;
  total_usage_hours: number;
  avg_signal_strength: number;
  total_movements: number;
  movement_breakdown: string;
  battery_cycles: number;
  data_errors: number;
  crm_order_id: string;
  crm_region: string;
}

interface ReportResponse {
  username: string;
  reports: ReportEntry[];
  cdn_urls?: string[];
  message?: string;
}

const ReportPage: React.FC = () => {
  const [user, setUser] = useState<UserInfo | null>(null);
  const [loading, setLoading] = useState(true);
  const [loadingReports, setLoadingReports] = useState(false);
  const [reportData, setReportData] = useState<ReportResponse | null>(null);
  const [error, setError] = useState<string | null>(null);

  const checkAuth = useCallback(async () => {
    try {
      const response = await fetch(`${AUTH_URL}/auth/status`, {
        credentials: 'include',
      });
      const data = await response.json();
      setUser(data);
    } catch (err) {
      setUser({ authenticated: false });
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    checkAuth();
  }, [checkAuth]);

  const handleLogin = () => {
    window.location.href = `${AUTH_URL}/auth/login`;
  };

  const handleYandexLogin = () => {
    window.location.href = `${AUTH_URL}/auth/yandex-login`;
  };

  const handleLogout = async () => {
    try {
      const response = await fetch(`${AUTH_URL}/auth/logout`, {
        method: 'POST',
        credentials: 'include',
      });
      const data = await response.json();
      setUser({ authenticated: false });
      window.location.href = data.redirectUrl;
    } catch (err) {
      setError('Logout failed');
    }
  };

  const fetchReport = async () => {
    try {
      setLoadingReports(true);
      setError(null);

      const response = await fetch(`${API_URL}/reports`, {
        credentials: 'include',
      });

      if (response.status === 401) {
        const refreshResponse = await fetch(`${AUTH_URL}/auth/me`, {
          credentials: 'include',
        });
        if (!refreshResponse.ok) {
          setUser({ authenticated: false });
          setError('Session expired. Please login again.');
          return;
        }
        const retryResponse = await fetch(`${API_URL}/reports`, {
          credentials: 'include',
        });
        if (!retryResponse.ok) {
          setError('Failed to fetch report');
          return;
        }
        const data: ReportResponse = await retryResponse.json();
        setReportData(data);
        return;
      }

      if (!response.ok) {
        setError('Failed to fetch report');
        return;
      }

      const data: ReportResponse = await response.json();
      setReportData(data);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'An error occurred');
    } finally {
      setLoadingReports(false);
    }
  };

  if (loading) {
    return (
      <div className="flex items-center justify-center min-h-screen bg-gray-100">
        <div className="text-gray-600">Loading...</div>
      </div>
    );
  }

  if (!user?.authenticated) {
    return (
      <div className="flex flex-col items-center justify-center min-h-screen bg-gray-100">
        <div className="p-8 bg-white rounded-lg shadow-md text-center">
          <h1 className="text-2xl font-bold mb-6">BionicPRO Prosthetic Reports</h1>
          <button
            onClick={handleLogin}
            className="w-full px-6 py-3 bg-blue-500 text-white rounded-lg hover:bg-blue-600 transition-colors mb-3"
          >
            Login with BionicPRO
          </button>
          <div className="flex items-center gap-2 mb-3">
            <hr className="flex-1 border-gray-300" />
            <span className="text-gray-400 text-sm">or</span>
            <hr className="flex-1 border-gray-300" />
          </div>
          <button
            onClick={handleYandexLogin}
            className="w-full px-6 py-3 bg-yellow-400 text-gray-800 rounded-lg hover:bg-yellow-500 transition-colors font-medium"
          >
            Sign in with Yandex ID
          </button>
        </div>
      </div>
    );
  }

  return (
    <div className="flex flex-col items-center justify-center min-h-screen bg-gray-100">
      <div className="p-8 bg-white rounded-lg shadow-md w-full max-w-5xl">
        <div className="flex justify-between items-center mb-6">
          <h1 className="text-2xl font-bold">Prosthetic Reports</h1>
          <button
            onClick={handleLogout}
            className="px-3 py-1 text-sm bg-gray-200 text-gray-700 rounded hover:bg-gray-300 transition-colors"
          >
            Logout
          </button>
        </div>

        {user.username && (
          <p className="text-gray-600 mb-4">Welcome, {user.username}</p>
        )}

        <button
          onClick={fetchReport}
          disabled={loadingReports}
          className={`w-full px-4 py-3 bg-blue-500 text-white rounded-lg hover:bg-blue-600 transition-colors ${
            loadingReports ? 'opacity-50 cursor-not-allowed' : ''
          }`}
        >
          {loadingReports ? 'Loading Report...' : 'View Report'}
        </button>

        {error && (
          <div className="mt-4 p-4 bg-red-100 text-red-700 rounded-lg">
            {error}
          </div>
        )}

        {reportData && reportData.message && (
          <div className="mt-4 p-4 bg-yellow-100 text-yellow-700 rounded-lg">
            {reportData.message}
          </div>
        )}

        {reportData && reportData.reports.length > 0 && (
          <div className="mt-6">
            <h2 className="text-lg font-semibold mb-3">Prosthetic Usage Report</h2>
            <div className="overflow-x-auto">
              <table className="min-w-full text-sm text-left border-collapse">
                <thead>
                  <tr className="bg-gray-200">
                    <th className="p-2 border">Date</th>
                    <th className="p-2 border">Prosthetic</th>
                    <th className="p-2 border">Type</th>
                    <th className="p-2 border">Usage (h)</th>
                    <th className="p-2 border">Signal</th>
                    <th className="p-2 border">Movements</th>
                    <th className="p-2 border">Battery</th>
                    <th className="p-2 border">Errors</th>
                    <th className="p-2 border">Region</th>
                    <th className="p-2 border">Download</th>
                  </tr>
                </thead>
                <tbody>
                  {reportData.reports.map((report, idx) => (
                    <tr key={idx} className="border-b hover:bg-gray-50">
                      <td className="p-2 border">{report.report_date}</td>
                      <td className="p-2 border">{report.prosthetic_id}</td>
                      <td className="p-2 border">{report.prosthetic_type}</td>
                      <td className="p-2 border">{report.total_usage_hours.toFixed(1)}</td>
                      <td className="p-2 border">{(report.avg_signal_strength * 100).toFixed(0)}%</td>
                      <td className="p-2 border">{report.total_movements.toLocaleString()}</td>
                      <td className="p-2 border">{report.battery_cycles}</td>
                      <td className="p-2 border">{report.data_errors}</td>
                      <td className="p-2 border">{report.crm_region}</td>
                      <td className="p-2 border">
                        {reportData.cdn_urls && reportData.cdn_urls[idx] ? (
                          <a
                            href={reportData.cdn_urls[idx]}
                            target="_blank"
                            rel="noopener noreferrer"
                            className="text-blue-600 underline hover:text-blue-800"
                          >
                            JSON
                          </a>
                        ) : (
                          <span className="text-gray-400">—</span>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {reportData.cdn_urls && reportData.cdn_urls.length > 0 && (
              <div className="mt-3 text-xs text-gray-500">
                Reports cached in S3 and served via CDN (localhost:8080)
              </div>
            )}
          </div>
        )}
      </div>
    </div>
  );
};

export default ReportPage;

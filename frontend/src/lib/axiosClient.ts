import axios from 'axios';
import { useAuthStore } from '../stores/authStore';
import { normalizeApiError } from './apiError';

export const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/$/, '');

export const axiosClient = axios.create({
  baseURL: API_BASE_URL,
  timeout: 15_000,
  headers: {
    Accept: 'application/json',
  },
});

axiosClient.interceptors.request.use((config) => {
  const token = useAuthStore.getState().token;
  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

axiosClient.interceptors.response.use(
  (response) => response,
  (error) => {
    if (axios.isCancel(error)) {
      return Promise.reject(error);
    }

    const apiError = normalizeApiError(error);

    // Clear stale session if server rejects JWT token (skip on login endpoint itself)
    const requestUrl = error?.config?.url ?? '';
    if (apiError.status === 401 && !requestUrl.includes('/auth/login')) {
      useAuthStore.getState().logout();
    }

    return Promise.reject(apiError);
  }
);

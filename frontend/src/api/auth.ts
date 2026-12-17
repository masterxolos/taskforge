import client from './client';
import type { AuthResponse, UserDto } from './types';

export async function register(email: string, password: string, displayName: string): Promise<AuthResponse> {
  const { data } = await client.post<AuthResponse>('/auth/register', { email, password, displayName });
  return data;
}

export async function login(email: string, password: string): Promise<AuthResponse> {
  const { data } = await client.post<AuthResponse>('/auth/login', { email, password });
  return data;
}

export async function getMe(): Promise<UserDto> {
  const { data } = await client.get<UserDto>('/auth/me');
  return data;
}

/** Profil fotoğrafını ayarlar (base64 data URL); null → fotoğrafı kaldırır. */
export async function setAvatar(avatarBase64: string | null): Promise<UserDto> {
  const { data } = await client.put<UserDto>('/auth/me/avatar', { avatarBase64 });
  return data;
}
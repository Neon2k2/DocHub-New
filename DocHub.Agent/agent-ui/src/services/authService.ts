import { User } from '../contexts/AuthContext'

const API_BASE_URL = __API_BASE_URL__

interface LoginRequest {
  emailOrUsername: string
  password: string
}

interface LoginResponse {
  token: string
  refreshToken: string
  expiresAt: string
  user: User
  moduleAccess: string[]
  roles: string[]
}

class AuthService {
  async login(email: string, password: string): Promise<LoginResponse> {
    const response = await fetch(`${API_BASE_URL}/Authentication/login`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({
        emailOrUsername: email,
        password: password
      } as LoginRequest)
    })

    if (!response.ok) {
      const errorData = await response.json().catch(() => ({}))
      throw new Error(errorData.message || `Login failed: ${response.status}`)
    }

    return response.json()
  }

  async refreshToken(refreshToken: string): Promise<LoginResponse> {
    const response = await fetch(`${API_BASE_URL}/Authentication/refresh`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({ refreshToken })
    })

    if (!response.ok) {
      throw new Error(`Token refresh failed: ${response.status}`)
    }

    return response.json()
  }

  async logout(): Promise<void> {
    const token = localStorage.getItem('dochub_token')
    if (!token) return

    try {
      await fetch(`${API_BASE_URL}/Authentication/logout`, {
        method: 'POST',
        headers: {
          'Authorization': `Bearer ${token}`,
          'Content-Type': 'application/json',
        }
      })
    } catch (error) {
      console.error('Logout error:', error)
    }
  }
}

export const authService = new AuthService()


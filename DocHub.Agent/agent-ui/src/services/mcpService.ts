// MCP Service for communicating with the Python MCP server
// This is a simplified implementation - in a real scenario, you'd use the MCP SDK

const MCP_SERVER_URL = __MCP_SERVER_URL__

class MCPService {
  private isConnected = false
  private token: string | null = null

  async connect(): Promise<void> {
    // Get token from localStorage
    this.token = localStorage.getItem('dochub_token')
    
    if (!this.token) {
      throw new Error('No authentication token found')
    }

    // In a real implementation, you would establish a proper MCP connection
    // For now, we'll simulate the connection
    this.isConnected = true
  }

  async disconnect(): Promise<void> {
    this.isConnected = false
  }

  async sendMessage(content: string, files?: File[]): Promise<string> {
    if (!this.isConnected || !this.token) {
      throw new Error('MCP server not connected')
    }

    try {
      // Prepare form data for file uploads
      const formData = new FormData()
      formData.append('message', content)
      formData.append('token', this.token)
      
      if (files && files.length > 0) {
        files.forEach((file, index) => {
          formData.append(`file_${index}`, file)
        })
      }

      // Send request to MCP server
      const response = await fetch(`${MCP_SERVER_URL}/chat`, {
        method: 'POST',
        body: formData
      })

      if (!response.ok) {
        throw new Error(`MCP request failed: ${response.status}`)
      }

      const result = await response.json()
      return result.response || 'No response received'
      
    } catch (error) {
      console.error('MCP service error:', error)
      throw error
    }
  }

  async listTools(): Promise<any[]> {
    if (!this.isConnected) {
      throw new Error('MCP server not connected')
    }

    try {
      const response = await fetch(`${MCP_SERVER_URL}/tools`, {
        method: 'GET',
        headers: {
          'Authorization': `Bearer ${this.token}`
        }
      })

      if (!response.ok) {
        throw new Error(`Failed to list tools: ${response.status}`)
      }

      return response.json()
    } catch (error) {
      console.error('Error listing tools:', error)
      throw error
    }
  }
}

export const mcpService = new MCPService()


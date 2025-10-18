import React, { createContext, useContext, useState, useEffect, ReactNode } from 'react'
import { mcpService } from '../services/mcpService'

interface Message {
  id: string
  type: 'user' | 'assistant' | 'system'
  content: string
  timestamp: Date
  files?: File[]
}

interface MCPContextType {
  messages: Message[]
  isConnected: boolean
  isLoading: boolean
  sendMessage: (content: string, files?: File[]) => Promise<void>
  clearMessages: () => void
}

const MCPContext = createContext<MCPContextType | undefined>(undefined)

export function MCPProvider({ children }: { children: ReactNode }) {
  const [messages, setMessages] = useState<Message[]>([])
  const [isConnected, setIsConnected] = useState(false)
  const [isLoading, setIsLoading] = useState(false)

  useEffect(() => {
    // Initialize MCP connection
    const initMCP = async () => {
      try {
        await mcpService.connect()
        setIsConnected(true)
        
        // Add welcome message
        setMessages([{
          id: '1',
          type: 'assistant',
          content: 'Hello! I\'m your DocHub AI assistant. I can help you with:\n\n• Sending experience letters to employees\n• Generating documents from templates\n• Processing Excel files\n• Managing files and signatures\n• Dashboard analytics\n\nWhat would you like to do today?',
          timestamp: new Date()
        }])
      } catch (error) {
        console.error('Failed to connect to MCP server:', error)
        setIsConnected(false)
      }
    }

    initMCP()

    return () => {
      mcpService.disconnect()
    }
  }, [])

  const sendMessage = async (content: string, files?: File[]) => {
    if (!isConnected) {
      console.error('MCP server not connected')
      return
    }

    const userMessage: Message = {
      id: Date.now().toString(),
      type: 'user',
      content,
      timestamp: new Date(),
      files
    }

    setMessages(prev => [...prev, userMessage])
    setIsLoading(true)

    try {
      const response = await mcpService.sendMessage(content, files)
      
      const assistantMessage: Message = {
        id: (Date.now() + 1).toString(),
        type: 'assistant',
        content: response,
        timestamp: new Date()
      }

      setMessages(prev => [...prev, assistantMessage])
    } catch (error) {
      console.error('Error sending message:', error)
      
      const errorMessage: Message = {
        id: (Date.now() + 1).toString(),
        type: 'system',
        content: `Error: ${error instanceof Error ? error.message : 'Unknown error occurred'}`,
        timestamp: new Date()
      }

      setMessages(prev => [...prev, errorMessage])
    } finally {
      setIsLoading(false)
    }
  }

  const clearMessages = () => {
    setMessages([])
  }

  return (
    <MCPContext.Provider value={{
      messages,
      isConnected,
      isLoading,
      sendMessage,
      clearMessages
    }}>
      {children}
    </MCPContext.Provider>
  )
}

export function useMCP() {
  const context = useContext(MCPContext)
  if (context === undefined) {
    throw new Error('useMCP must be used within an MCPProvider')
  }
  return context
}


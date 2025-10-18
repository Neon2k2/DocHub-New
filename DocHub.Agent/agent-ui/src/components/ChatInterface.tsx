import React from 'react'
import { useMCP } from '../contexts/MCPContext'
import MessageList from './MessageList'
import MessageInput from './MessageInput'
import StatusIndicator from './StatusIndicator'

export default function ChatInterface() {
  const { isConnected, isLoading } = useMCP()

  return (
    <div className="h-full flex flex-col">
      <div className="flex-1 overflow-hidden">
        <MessageList />
      </div>
      
      <div className="border-t border-gray-200/50 bg-white/80 backdrop-blur-md">
        <div className="px-6 py-3">
          <StatusIndicator isConnected={isConnected} isLoading={isLoading} />
        </div>
        <div className="px-6 pb-6">
          <MessageInput />
        </div>
      </div>
    </div>
  )
}


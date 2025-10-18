import React from 'react'
import { Wifi, WifiOff, Loader2 } from 'lucide-react'

interface StatusIndicatorProps {
  isConnected: boolean
  isLoading: boolean
}

export default function StatusIndicator({ isConnected, isLoading }: StatusIndicatorProps) {
  if (isLoading) {
    return (
      <div className="flex items-center space-x-3 text-blue-600">
        <div className="w-2 h-2 bg-blue-600 rounded-full animate-pulse"></div>
        <Loader2 className="w-4 h-4 animate-spin" />
        <span className="text-sm font-medium">AI is thinking...</span>
      </div>
    )
  }

  if (isConnected) {
    return (
      <div className="flex items-center space-x-3 text-green-600">
        <div className="w-2 h-2 bg-green-500 rounded-full animate-pulse"></div>
        <Wifi className="w-4 h-4" />
        <span className="text-sm font-medium">Connected to DocHub Agent</span>
      </div>
    )
  }

  return (
    <div className="flex items-center space-x-3 text-red-600">
      <div className="w-2 h-2 bg-red-500 rounded-full"></div>
      <WifiOff className="w-4 h-4" />
      <span className="text-sm font-medium">Disconnected from DocHub Agent</span>
    </div>
  )
}


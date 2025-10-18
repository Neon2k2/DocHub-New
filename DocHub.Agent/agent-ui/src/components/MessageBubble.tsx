import React from 'react'
import { Message } from '../contexts/MCPContext'
import { User, Bot, AlertCircle } from 'lucide-react'

interface MessageBubbleProps {
  message: Message
}

export default function MessageBubble({ message }: MessageBubbleProps) {
  const isUser = message.type === 'user'
  const isSystem = message.type === 'system'

  const formatContent = (content: string) => {
    // Simple formatting for line breaks and basic markdown
    return content.split('\n').map((line, index) => (
      <React.Fragment key={index}>
        {line}
        {index < content.split('\n').length - 1 && <br />}
      </React.Fragment>
    ))
  }

  return (
    <div className={`flex ${isUser ? 'justify-end' : 'justify-start'}`}>
      <div className={`flex items-start space-x-4 max-w-4xl ${isUser ? 'flex-row-reverse space-x-reverse' : ''}`}>
        {/* Avatar */}
        <div className={`flex-shrink-0 w-10 h-10 rounded-2xl flex items-center justify-center shadow-md ${
          isUser 
            ? 'bg-gradient-to-br from-blue-600 to-indigo-600' 
            : isSystem 
            ? 'bg-gradient-to-br from-red-500 to-pink-500' 
            : 'bg-gradient-to-br from-gray-600 to-gray-700'
        }`}>
          {isUser ? (
            <User className="w-5 h-5 text-white" />
          ) : isSystem ? (
            <AlertCircle className="w-5 h-5 text-white" />
          ) : (
            <Bot className="w-5 h-5 text-white" />
          )}
        </div>

        {/* Message content */}
        <div className={`flex flex-col ${isUser ? 'items-end' : 'items-start'}`}>
          <div className={`px-5 py-4 rounded-2xl shadow-sm ${
            isUser 
              ? 'bg-gradient-to-br from-blue-600 to-indigo-600 text-white' 
              : isSystem
              ? 'bg-red-50 text-red-800 border border-red-200'
              : 'bg-white text-gray-900 border border-gray-200/50 shadow-md'
          }`}>
            <div className="text-sm whitespace-pre-wrap leading-relaxed">
              {formatContent(message.content)}
            </div>
          </div>
          
          {/* Files */}
          {message.files && message.files.length > 0 && (
            <div className="mt-3 space-y-2">
              {message.files.map((file, index) => (
                <div key={index} className="flex items-center space-x-2 text-xs text-gray-600 bg-white/80 px-3 py-2 rounded-xl border border-gray-200/50 shadow-sm">
                  <span className="text-lg">📎</span>
                  <span className="font-medium">{file.name}</span>
                  <span className="text-gray-400">({(file.size / 1024).toFixed(1)} KB)</span>
                </div>
              ))}
            </div>
          )}
          
          {/* Timestamp */}
          <div className={`text-xs text-gray-400 mt-2 ${isUser ? 'text-right' : 'text-left'}`}>
            {message.timestamp.toLocaleTimeString()}
          </div>
        </div>
      </div>
    </div>
  )
}


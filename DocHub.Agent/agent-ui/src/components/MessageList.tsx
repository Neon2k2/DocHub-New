import React, { useEffect, useRef } from 'react'
import { useMCP } from '../contexts/MCPContext'
import MessageBubble from './MessageBubble'

export default function MessageList() {
  const { messages } = useMCP()
  const messagesEndRef = useRef<HTMLDivElement>(null)

  const scrollToBottom = () => {
    messagesEndRef.current?.scrollIntoView({ behavior: 'smooth' })
  }

  useEffect(() => {
    scrollToBottom()
  }, [messages])

  return (
    <div className="h-full overflow-y-auto px-6 py-8 space-y-6">
      {messages.length === 0 ? (
        <div className="flex items-center justify-center h-full">
          <div className="text-center max-w-md">
            <div className="w-20 h-20 bg-gradient-to-br from-blue-100 to-indigo-100 rounded-2xl flex items-center justify-center mx-auto mb-6 shadow-lg">
              <span className="text-3xl">🤖</span>
            </div>
            <h3 className="text-2xl font-semibold text-gray-900 mb-3">Welcome to DocHub Agent</h3>
            <p className="text-gray-600 text-lg mb-6">I'm your AI assistant for document automation. I can help you:</p>
            <div className="grid grid-cols-1 gap-3 text-left">
              <div className="flex items-center space-x-3 p-3 bg-white/60 rounded-xl border border-gray-200/50">
                <div className="w-8 h-8 bg-blue-100 rounded-lg flex items-center justify-center">
                  <span className="text-blue-600 text-sm">📄</span>
                </div>
                <span className="text-gray-700">Generate and send documents</span>
              </div>
              <div className="flex items-center space-x-3 p-3 bg-white/60 rounded-xl border border-gray-200/50">
                <div className="w-8 h-8 bg-green-100 rounded-lg flex items-center justify-center">
                  <span className="text-green-600 text-sm">📊</span>
                </div>
                <span className="text-gray-700">Process Excel files and data</span>
              </div>
              <div className="flex items-center space-x-3 p-3 bg-white/60 rounded-xl border border-gray-200/50">
                <div className="w-8 h-8 bg-purple-100 rounded-lg flex items-center justify-center">
                  <span className="text-purple-600 text-sm">📎</span>
                </div>
                <span className="text-gray-700">Intelligently map attachments</span>
              </div>
            </div>
          </div>
        </div>
      ) : (
        <>
          {messages.map((message) => (
            <MessageBubble key={message.id} message={message} />
          ))}
          <div ref={messagesEndRef} />
        </>
      )}
    </div>
  )
}


import React, { useState, useRef } from 'react'
import { useMCP } from '../contexts/MCPContext'
import { Send, Paperclip, X } from 'lucide-react'
import FileUpload from './FileUpload'

export default function MessageInput() {
  const { sendMessage, isLoading } = useMCP()
  const [message, setMessage] = useState('')
  const [files, setFiles] = useState<File[]>([])
  const [showFileUpload, setShowFileUpload] = useState(false)
  const textareaRef = useRef<HTMLTextAreaElement>(null)

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    
    if (!message.trim() && files.length === 0) return
    if (isLoading) return

    try {
      // If user has files but no message, suggest a default message
      let messageToSend = message.trim()
      if (files.length > 0 && !messageToSend) {
        messageToSend = "Process these files and send them to the employees"
      }
      
      await sendMessage(messageToSend, files.length > 0 ? files : undefined)
      setMessage('')
      setFiles([])
      setShowFileUpload(false)
      
      // Reset textarea height
      if (textareaRef.current) {
        textareaRef.current.style.height = 'auto'
      }
    } catch (error) {
      console.error('Error sending message:', error)
    }
  }

  const handleKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === 'Enter' && !e.shiftKey) {
      e.preventDefault()
      handleSubmit(e)
    }
  }

  const handleTextareaChange = (e: React.ChangeEvent<HTMLTextAreaElement>) => {
    setMessage(e.target.value)
    
    // Auto-resize textarea
    const textarea = e.target
    textarea.style.height = 'auto'
    textarea.style.height = `${Math.min(textarea.scrollHeight, 120)}px`
  }

  const removeFile = (index: number) => {
    setFiles(prev => prev.filter((_, i) => i !== index))
  }

  const handleFilesSelected = (selectedFiles: File[]) => {
    setFiles(prev => [...prev, ...selectedFiles])
    setShowFileUpload(false)
  }

  return (
    <div className="space-y-4">
      {/* File preview */}
      {files.length > 0 && (
        <div className="flex flex-wrap gap-3">
          {files.map((file, index) => (
            <div key={index} className="flex items-center space-x-3 bg-white/80 backdrop-blur-sm rounded-xl px-4 py-3 border border-gray-200/50 shadow-sm">
              <div className="w-8 h-8 bg-blue-100 rounded-lg flex items-center justify-center">
                <span className="text-blue-600 text-sm">📎</span>
              </div>
              <div className="flex-1 min-w-0">
                <p className="text-sm font-medium text-gray-900 truncate">{file.name}</p>
                <p className="text-xs text-gray-500">{(file.size / 1024).toFixed(1)} KB</p>
              </div>
              <button
                onClick={() => removeFile(index)}
                className="text-gray-400 hover:text-red-500 transition-colors p-1 rounded-lg hover:bg-red-50"
              >
                <X className="w-4 h-4" />
              </button>
            </div>
          ))}
        </div>
      )}

      {/* File upload modal */}
      {showFileUpload && (
        <div className="mb-4">
          <FileUpload
            onFilesSelected={handleFilesSelected}
            onClose={() => setShowFileUpload(false)}
          />
        </div>
      )}

      {/* Message input form */}
      <form onSubmit={handleSubmit} className="flex items-end space-x-4">
        <div className="flex-1 relative">
          <textarea
            ref={textareaRef}
            value={message}
            onChange={handleTextareaChange}
            onKeyDown={handleKeyDown}
            placeholder={files.length > 0 ? "Describe what to do with these files... (Shift+Enter for new line)" : "Type your message... (Shift+Enter for new line)"}
            className="w-full px-5 py-4 pr-14 border border-gray-200/50 rounded-2xl resize-none focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500/50 bg-white/80 backdrop-blur-sm shadow-sm transition-all duration-200"
            rows={1}
            style={{ minHeight: '56px', maxHeight: '120px' }}
            disabled={isLoading}
          />
          
          <button
            type="button"
            onClick={() => setShowFileUpload(!showFileUpload)}
            className="absolute right-4 top-1/2 transform -translate-y-1/2 text-gray-400 hover:text-blue-600 transition-colors p-2 rounded-lg hover:bg-blue-50"
            disabled={isLoading}
          >
            <Paperclip className="w-5 h-5" />
          </button>
        </div>
        
        <button
          type="submit"
          disabled={(!message.trim() && files.length === 0) || isLoading}
          className="px-6 py-4 bg-gradient-to-r from-blue-600 to-indigo-600 text-white rounded-2xl hover:from-blue-700 hover:to-indigo-700 disabled:opacity-50 disabled:cursor-not-allowed transition-all duration-200 shadow-lg hover:shadow-xl transform hover:scale-105 disabled:transform-none"
        >
          <Send className="w-5 h-5" />
        </button>
      </form>
    </div>
  )
}

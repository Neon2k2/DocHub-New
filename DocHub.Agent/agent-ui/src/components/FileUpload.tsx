import React, { useCallback } from 'react'
import { useDropzone } from 'react-dropzone'
import { Upload, File, X } from 'lucide-react'

interface FileUploadProps {
  onFilesSelected: (files: File[]) => void
  onClose: () => void
}

export default function FileUpload({ onFilesSelected, onClose }: FileUploadProps) {
  const onDrop = useCallback((acceptedFiles: File[]) => {
    onFilesSelected(acceptedFiles)
  }, [onFilesSelected])

  const { getRootProps, getInputProps, isDragActive } = useDropzone({
    onDrop,
    accept: {
      'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet': ['.xlsx'],
      'application/vnd.ms-excel': ['.xls'],
      'application/vnd.openxmlformats-officedocument.wordprocessingml.document': ['.docx'],
      'application/pdf': ['.pdf'],
      'image/jpeg': ['.jpg', '.jpeg'],
      'image/png': ['.png']
    },
    maxSize: 50 * 1024 * 1024, // 50MB
    multiple: true
  })

  return (
    <div className="border border-gray-300 rounded-lg p-4 bg-gray-50">
      <div className="flex items-center justify-between mb-3">
        <h3 className="text-sm font-medium text-gray-900">Upload Files</h3>
        <button
          onClick={onClose}
          className="text-gray-400 hover:text-gray-600"
        >
          <X className="w-4 h-4" />
        </button>
      </div>
      
      <div
        {...getRootProps()}
        className={`border-2 border-dashed rounded-lg p-6 text-center cursor-pointer transition-colors ${
          isDragActive 
            ? 'border-primary-500 bg-primary-50' 
            : 'border-gray-300 hover:border-gray-400'
        }`}
      >
        <input {...getInputProps()} />
        
        <div className="flex flex-col items-center space-y-2">
          <div className="w-12 h-12 bg-gray-200 rounded-full flex items-center justify-center">
            {isDragActive ? (
              <Upload className="w-6 h-6 text-primary-600" />
            ) : (
              <File className="w-6 h-6 text-gray-500" />
            )}
          </div>
          
          <div>
            {isDragActive ? (
              <p className="text-sm text-primary-600 font-medium">Drop files here...</p>
            ) : (
              <>
                <p className="text-sm text-gray-600">
                  Drag & drop files here, or <span className="text-primary-600 font-medium">click to select</span>
                </p>
                <p className="text-xs text-gray-500 mt-1">
                  Supports: Excel (.xlsx, .xls), Word (.docx), PDF, Images (.jpg, .png)
                </p>
                <p className="text-xs text-gray-500">Max file size: 50MB</p>
              </>
            )}
          </div>
        </div>
      </div>
    </div>
  )
}


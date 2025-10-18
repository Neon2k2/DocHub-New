import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// https://vitejs.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    host: true
  },
  define: {
    __API_BASE_URL__: JSON.stringify(process.env.VITE_DOCHUB_API_URL || 'http://localhost:5000/api'),
    __SIGNALR_URL__: JSON.stringify(process.env.VITE_SIGNALR_URL || 'http://localhost:5000/notificationHub'),
    __MCP_SERVER_URL__: JSON.stringify(process.env.VITE_MCP_SERVER_URL || 'http://localhost:3100'),
    __APP_NAME__: JSON.stringify('DocHub Agent'),
    __APP_VERSION__: JSON.stringify('1.0.0')
  }
})


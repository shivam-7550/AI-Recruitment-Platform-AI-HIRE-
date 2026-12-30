import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// Both the default dotnet run profile and start-app.cmd use this loopback port.
const backend = { target: 'http://localhost:5213', changeOrigin: true }

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5174,
    strictPort: true,
    proxy: {
      '/api': backend,
      '/profile-images': backend,
    },
  },
})

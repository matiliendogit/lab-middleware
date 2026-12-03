import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// D31: el Host sirve el front compilado desde su wwwroot. En desarrollo, /api va al Host local.
export default defineConfig({
  plugins: [react()],
  build: {
    outDir: '../src/LabMiddleware.Host/wwwroot',
    emptyOutDir: true,
    // Se sirve en la LAN desde el Host, sin internet: un solo paquete grande no es un problema.
    chunkSizeWarningLimit: 1000,
  },
  server: {
    proxy: {
      '/api': 'http://localhost:5109',
    },
  },
})
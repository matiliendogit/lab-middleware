// Roboto local (doc 07 §1.1): la LAN no tiene internet. Alcanza con el alfabeto latino.
import '@fontsource/roboto/latin-400.css'
import '@fontsource/roboto/latin-500.css'
import '@fontsource/roboto/latin-700.css'
import CssBaseline from '@mui/material/CssBaseline'
import { ThemeProvider } from '@mui/material/styles'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router'
import App from './App'
import { theme } from './theme'

// Decisión de MATI (03/12): sin SignalR. Cada pantalla vuelve a pedir sus datos cada 5 s; las acciones, enseguida.
const RefreshIntervalMilliseconds = 5000

const queryClient = new QueryClient({
  defaultOptions: {
    queries: { refetchInterval: RefreshIntervalMilliseconds },
  },
})

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <QueryClientProvider client={queryClient}>
        <BrowserRouter>
          <App />
        </BrowserRouter>
      </QueryClientProvider>
    </ThemeProvider>
  </StrictMode>,
)

import { createTheme } from '@mui/material/styles'

// D32: paleta apta para salud (blanco, gris, azul). Contrastes en docs/07 §1.1.
export const theme = createTheme({
  palette: {
    mode: 'light',
    primary: { main: '#1565C0', dark: '#0D47A1', light: '#E3F2FD', contrastText: '#FFFFFF' },
    secondary: { main: '#546E7A', contrastText: '#FFFFFF' },
    background: { default: '#F5F7FA', paper: '#FFFFFF' },
    text: { primary: '#1F2933', secondary: '#52606D' },
    divider: '#D9E2EC',
    error: { main: '#B71C1C', light: '#FDECEA', contrastText: '#FFFFFF' },
    warning: { main: '#8A4B00', light: '#FFF4E5', contrastText: '#FFFFFF' },
    success: { main: '#1B5E20', light: '#EDF7ED', contrastText: '#FFFFFF' },
    info: { main: '#01579B', light: '#E5F4FD', contrastText: '#FFFFFF' },
  },
  typography: { fontSize: 14 },
})

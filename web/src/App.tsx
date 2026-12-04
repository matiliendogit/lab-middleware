import AppBar from '@mui/material/AppBar'
import Button from '@mui/material/Button'
import Container from '@mui/material/Container'
import Toolbar from '@mui/material/Toolbar'
import Typography from '@mui/material/Typography'
import { Link, Route, Routes } from 'react-router'
import StatusBar from './components/StatusBar'
import ConfigPage from './pages/ConfigPage'
import ControlsPage from './pages/ControlsPage'
import ProtocolDetailPage from './pages/ProtocolDetailPage'
import ProtocolSheetPage from './pages/ProtocolSheetPage'
import ProtocolsPage from './pages/ProtocolsPage'
import SamplesPage from './pages/SamplesPage'
import TrayPage from './pages/TrayPage'

/** El armazón de todas las pantallas: menú, barra de estado y la pantalla elegida (doc 07 §2). */
export default function App() {
  return (
    <>
      <AppBar position="static" elevation={0} sx={{ displayPrint: 'none' }}>
        <Toolbar variant="dense">
          <Typography variant="h6" component="h1" sx={{ mr: 4 }}>
            Middleware de laboratorio
          </Typography>
          <Button color="inherit" component={Link} to="/">
            Protocolos
          </Button>
          <Button color="inherit" component={Link} to="/bandeja">
            Bandeja
          </Button>
          <Button color="inherit" component={Link} to="/muestras">
            Muestras
          </Button>
          <Button color="inherit" component={Link} to="/controles">
            Controles
          </Button>
          <Button color="inherit" component={Link} to="/configuracion">
            Configuración
          </Button>
        </Toolbar>
      </AppBar>
      <StatusBar />
      <Container maxWidth="xl" sx={{ py: 2 }}>
        <Routes>
          <Route path="/" element={<ProtocolsPage />} />
          <Route path="/protocolos/:number" element={<ProtocolDetailPage />} />
          <Route path="/protocolos/:number/hoja" element={<ProtocolSheetPage />} />
          <Route path="/bandeja" element={<TrayPage />} />
          <Route path="/muestras" element={<SamplesPage />} />
          <Route path="/controles" element={<ControlsPage />} />
          <Route path="/configuracion" element={<ConfigPage />} />
        </Routes>
      </Container>
    </>
  )
}

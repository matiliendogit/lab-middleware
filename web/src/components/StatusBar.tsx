import FolderIcon from '@mui/icons-material/Folder'
import HistoryIcon from '@mui/icons-material/History'
import LinkIcon from '@mui/icons-material/Link'
import LinkOffIcon from '@mui/icons-material/LinkOff'
import MailIcon from '@mui/icons-material/Mail'
import Chip from '@mui/material/Chip'
import Stack from '@mui/material/Stack'
import { useQuery } from '@tanstack/react-query'
import { api } from '../api/endpoints'
import { formatTime } from '../format'

/** La barra de estado de todas las pantallas (doc 07 §2.1). "Sin mensajes" es un dato, no una alarma (R4). */
export default function StatusBar() {
  const { data: status } = useQuery({ queryKey: ['status'], queryFn: api.status })
  if (!status) {
    return null
  }

  const isConnected = status.deviceConnectedSince !== null
  const deviceText = isConnected
    ? `BS-200E conectado desde ${formatTime(status.deviceConnectedSince)}`
    : `BS-200E desconectado${status.deviceDisconnectedSince ? ` desde ${formatTime(status.deviceDisconnectedSince)}` : ''}`
  const folderText = status.pdfFolderAvailable === false ? 'Carpeta de PDF no disponible' : 'Carpeta de PDF disponible'

  return (
    <Stack direction="row" spacing={1} sx={{ px: 2, py: 1, flexWrap: 'wrap', rowGap: 1, bgcolor: 'background.paper', displayPrint: 'none' }}>
      <Chip
        size="small"
        icon={isConnected ? <LinkIcon /> : <LinkOffIcon />}
        color={isConnected ? 'success' : 'error'}
        variant="outlined"
        label={deviceText}
      />
      <Chip
        size="small"
        icon={<MailIcon />}
        variant="outlined"
        label={status.lastMessageAt ? `Último mensaje ${formatTime(status.lastMessageAt)}` : 'Sin mensajes'}
      />
      <Chip
        size="small"
        icon={<FolderIcon />}
        variant="outlined"
        color={status.pdfFolderAvailable === false ? 'error' : 'default'}
        label={folderText}
      />
      <Chip size="small" color="warning" variant="outlined" label={`Sin asignar: ${status.unassignedCount}`} />
      <Chip size="small" color="warning" variant="outlined" label={`En revisión: ${status.reviewCount}`} />
      <Chip size="small" color="info" variant="outlined" label={`Esperando protocolo: ${status.waitingCount}`} />
      {status.overdueCount > 0 && (
        // Doc 03 §6: lo sin resolver no se purga solo; se avisa para que el operador decida.
        <Chip
          size="small"
          color="warning"
          icon={<HistoryIcon />}
          label={`Sin resolver de jornadas anteriores: ${status.overdueCount}`}
        />
      )}
    </Stack>
  )
}

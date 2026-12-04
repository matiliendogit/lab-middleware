import EditIcon from '@mui/icons-material/Edit'
import PriorityHighIcon from '@mui/icons-material/PriorityHigh'
import SyncProblemIcon from '@mui/icons-material/SyncProblem'
import AddIcon from '@mui/icons-material/Add'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import Link from '@mui/material/Link'
import Paper from '@mui/material/Paper'
import Stack from '@mui/material/Stack'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableHead from '@mui/material/TableHead'
import TableRow from '@mui/material/TableRow'
import TextField from '@mui/material/TextField'
import ToggleButton from '@mui/material/ToggleButton'
import ToggleButtonGroup from '@mui/material/ToggleButtonGroup'
import Tooltip from '@mui/material/Tooltip'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link as RouterLink, useNavigate } from 'react-router'
import { api, type ProtocolFilter } from '../api/endpoints'
import ProtocolFormDialog from '../components/ProtocolFormDialog'
import StateChip from '../components/StateChip'
import { protocolChip } from '../components/stateLook'
import { formatDate, formatDateTime } from '../format'

const filters: { value: ProtocolFilter; label: string }[] = [
  { value: 'Pending', label: 'Pendientes' },
  { value: 'InReview', label: 'Con revisión' },
  { value: 'Complete', label: 'Completos' },
  { value: 'All', label: 'Todos' },
]

/** La pantalla principal (doc 07 §2.2): los protocolos con su avance. */
export default function ProtocolsPage() {
  const [filter, setFilter] = useState<ProtocolFilter>('Pending')
  const [search, setSearch] = useState('')
  const [isCreating, setIsCreating] = useState(false)
  const navigate = useNavigate()
  const { data: protocols, error } = useQuery({
    queryKey: ['protocols', filter, search],
    queryFn: () => api.protocols(filter, search),
  })

  return (
    <Stack spacing={2}>
      <Stack direction="row" spacing={2} sx={{ alignItems: 'center' }}>
        <ToggleButtonGroup
          size="small"
          exclusive
          value={filter}
          onChange={(_, value: ProtocolFilter | null) => value && setFilter(value)}
        >
          {filters.map((option) => (
            <ToggleButton key={option.value} value={option.value}>
              {option.label}
            </ToggleButton>
          ))}
        </ToggleButtonGroup>
        <TextField size="small" label="Buscar por número" value={search} onChange={(event) => setSearch(event.target.value)} />
        <Box sx={{ flexGrow: 1 }} />
        <Button variant="outlined" startIcon={<AddIcon />} onClick={() => setIsCreating(true)}>
          Crear protocolo a mano
        </Button>
      </Stack>
      {error && <Alert severity="error">{error.message}</Alert>}
      <Paper variant="outlined">
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>Protocolo</TableCell>
              <TableCell>Paciente</TableCell>
              <TableCell>Fecha</TableCell>
              <TableCell>Avance</TableCell>
              <TableCell>Estado</TableCell>
              <TableCell>Impreso</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {protocols?.map((protocol) => (
              <TableRow key={protocol.id} hover>
                <TableCell>
                  <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                    <Link component={RouterLink} to={`/protocolos/${protocol.number}`}>
                      {protocol.number}
                    </Link>
                    {protocol.number !== protocol.originalNumber && (
                      <Tooltip title={`Número original: ${protocol.originalNumber}`}>
                        <Chip size="small" icon={<EditIcon />} label="Editado" variant="outlined" />
                      </Tooltip>
                    )}
                    {protocol.isUrgent && <Chip size="small" color="error" icon={<PriorityHighIcon />} label="Urgente" />}
                  </Stack>
                </TableCell>
                <TableCell>{protocol.patientName}</TableCell>
                <TableCell>{formatDate(protocol.date)}</TableCell>
                <TableCell>
                  {protocol.received}/{protocol.requested}
                </TableCell>
                <TableCell>
                  <StateChip look={protocolChip(protocol.status)} />
                </TableCell>
                <TableCell>
                  <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                    <span>{protocol.lastPrintedAt ? formatDateTime(protocol.lastPrintedAt) : 'No'}</span>
                    {protocol.changedSincePrint && <Chip size="small" color="warning" icon={<SyncProblemIcon />} label="Cambió" />}
                  </Stack>
                </TableCell>
              </TableRow>
            ))}
            {protocols?.length === 0 && (
              <TableRow>
                <TableCell colSpan={6}>No hay protocolos con este filtro.</TableCell>
              </TableRow>
            )}
          </TableBody>
        </Table>
      </Paper>
      {isCreating && (
        <ProtocolFormDialog onSaved={(number) => navigate(`/protocolos/${number}`)} onClose={() => setIsCreating(false)} />
      )}
    </Stack>
  )
}

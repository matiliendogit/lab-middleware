import EditIcon from '@mui/icons-material/Edit'
import PrintIcon from '@mui/icons-material/Print'
import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Paper from '@mui/material/Paper'
import Stack from '@mui/material/Stack'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableHead from '@mui/material/TableHead'
import TableRow from '@mui/material/TableRow'
import Typography from '@mui/material/Typography'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link as RouterLink, useNavigate, useParams } from 'react-router'
import { api, type ResultDto } from '../api/endpoints'
import { useApiAction } from '../api/useApiAction'
import ActionFeedback from '../components/ActionFeedback'
import DeterminationRows from '../components/DeterminationRows'
import PromptDialog from '../components/PromptDialog'
import ProtocolFormDialog from '../components/ProtocolFormDialog'
import { formatDate, formatDateTime } from '../format'

/** El detalle de un protocolo (doc 07 §2.2): una fila por determinación pedida (R30), con sus acciones. */
export default function ProtocolDetailPage() {
  const { number = '' } = useParams()
  const { data: protocol, error } = useQuery({ queryKey: ['protocol', number], queryFn: () => api.protocol(number) })
  // Solo para avisar si la hoja impresa quedó vieja (doc 07 §3.2).
  const { data: sheet } = useQuery({ queryKey: ['sheet', number], queryFn: () => api.sheet(number) })
  const action = useApiAction()
  const [selected, setSelected] = useState<ResultDto[]>([])
  const [isAskingFactor, setIsAskingFactor] = useState(false)
  const [isEditing, setIsEditing] = useState(false)
  const navigate = useNavigate()

  if (error) {
    return <Alert severity="error">{error.message}</Alert>
  }

  if (!protocol) {
    return null
  }

  function toggle(result: ResultDto) {
    const isSelected = selected.some((other) => other.id === result.id)
    setSelected(isSelected ? selected.filter((other) => other.id !== result.id) : [...selected, result])
  }

  function applyFactor(factor: string) {
    // Doc 06 §6.1: el mismo factor a varios resultados de una vez; o se aplica a todos o a ninguno.
    const results = selected.map((result) => ({ resultId: result.id, expectedVersion: result.valueVersion }))
    action.mutate(() => api.applyFactor({ results, factor, note: null }), { onSuccess: () => setSelected([]) })
  }

  const patient = protocol.patient
  return (
    <Stack spacing={2}>
      <Paper variant="outlined" sx={{ p: 2 }}>
        <Stack direction="row" spacing={2} sx={{ alignItems: 'center' }}>
          <Typography variant="h5" component="h2" sx={{ flexGrow: 1 }}>
            Protocolo {protocol.number}
            {protocol.number !== protocol.originalNumber && ` (original ${protocol.originalNumber})`}
            {protocol.origin === 'Manual' && ' · creado a mano'}
          </Typography>
          <Button size="small" startIcon={<EditIcon />} onClick={() => setIsEditing(true)}>
            Editar datos
          </Button>
          <Button size="small" variant="contained" startIcon={<PrintIcon />} component={RouterLink} to={`/protocolos/${protocol.number}/hoja`}>
            Hoja
          </Button>
        </Stack>
        <Typography>
          {patient.name} · {patient.ageText} años · Médico: {patient.physician} · {patient.healthInsurance}
        </Typography>
        <Typography color="text.secondary">
          {formatDate(protocol.date)} {protocol.timeText} {protocol.freeTextLines.join(' ')}
        </Typography>
      </Paper>
      {sheet?.changedSincePrint && sheet.lastPrint && (
        <Alert severity="warning">
          Cambió desde la impresión (versión {sheet.lastPrint.version}, {formatDateTime(sheet.lastPrint.printedAt)}): la hoja impresa
          está desactualizada.
        </Alert>
      )}
      <ActionFeedback action={action} />
      <Stack direction="row" spacing={2} sx={{ alignItems: 'center' }}>
        <Button variant="contained" disabled={selected.length === 0} onClick={() => setIsAskingFactor(true)}>
          Aplicar factor a {selected.length} seleccionado{selected.length === 1 ? '' : 's'}
        </Button>
        <Typography variant="body2" color="text.secondary">
          ✎ = valor modificado respecto del equipo (D9); ver el detalle de cada resultado.
        </Typography>
      </Stack>
      <Paper variant="outlined">
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell padding="checkbox" />
              <TableCell>Determinación</TableCell>
              <TableCell>Valor</TableCell>
              <TableCell>Unidad</TableCell>
              <TableCell>Estado</TableCell>
              <TableCell align="right">Acciones</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {protocol.determinations.map((determination) => (
              <DeterminationRows
                key={determination.id}
                determination={determination}
                selectedIds={selected.map((result) => result.id)}
                onToggle={toggle}
                action={action}
              />
            ))}
          </TableBody>
        </Table>
      </Paper>
      {isEditing && (
        <ProtocolFormDialog
          protocol={protocol}
          onSaved={(newNumber) => {
            setIsEditing(false)
            navigate(`/protocolos/${newNumber}`, { replace: true })
          }}
          onClose={() => setIsEditing(false)}
        />
      )}
      {isAskingFactor && (
        <PromptDialog title="Factor de dilución" label="Multiplicar por" onConfirm={applyFactor} onClose={() => setIsAskingFactor(false)} />
      )}
    </Stack>
  )
}

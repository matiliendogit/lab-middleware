import AddIcon from '@mui/icons-material/Add'
import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Paper from '@mui/material/Paper'
import Stack from '@mui/material/Stack'
import Tab from '@mui/material/Tab'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableHead from '@mui/material/TableHead'
import TableRow from '@mui/material/TableRow'
import Tabs from '@mui/material/Tabs'
import Typography from '@mui/material/Typography'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { api, type ReviewTab } from '../api/endpoints'
import { useApiAction } from '../api/useApiAction'
import ActionFeedback from '../components/ActionFeedback'
import CaseCard from '../components/CaseCard'
import ProtocolFormDialog from '../components/ProtocolFormDialog'
import { formatDateTime } from '../format'

type TrayTab = ReviewTab | 'Waiting'

/** La bandeja (doc 07 §2.3): sin asignar, revisión y, aparte y con menos peso, esperando protocolo. */
export default function TrayPage() {
  const [tab, setTab] = useState<TrayTab>('Unassigned')
  const { data: status } = useQuery({ queryKey: ['status'], queryFn: api.status })
  const action = useApiAction()
  const [isCreating, setIsCreating] = useState(false)
  const navigate = useNavigate()

  return (
    <Stack spacing={2}>
      <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between' }}>
        <Tabs value={tab} onChange={(_, value: TrayTab) => setTab(value)}>
          <Tab value="Unassigned" label={`Sin asignar (${status?.unassignedCount ?? 0})`} />
          <Tab value="Review" label={`Revisión (${status?.reviewCount ?? 0})`} />
          <Tab value="Waiting" label={`Esperando protocolo (${status?.waitingCount ?? 0})`} />
        </Tabs>
        {/* Doc 07 §2.3: si el PDF no existe, se crea el protocolo y después se asigna desde la bandeja. */}
        <Button variant="outlined" startIcon={<AddIcon />} onClick={() => setIsCreating(true)}>
          Crear protocolo a mano
        </Button>
      </Stack>
      <ActionFeedback action={action} />
      {tab === 'Waiting' ? <WaitingList /> : <CaseList tab={tab} action={action} />}
      {isCreating && (
        <ProtocolFormDialog onSaved={(number) => navigate(`/protocolos/${number}`)} onClose={() => setIsCreating(false)} />
      )}
    </Stack>
  )
}

function CaseList({ tab, action }: { tab: ReviewTab; action: ReturnType<typeof useApiAction> }) {
  const { data: cases, error } = useQuery({ queryKey: ['cases', tab], queryFn: () => api.cases(tab) })

  if (error) {
    return <Alert severity="error">{error.message}</Alert>
  }

  if (cases?.length === 0) {
    return <Typography color="text.secondary">No hay nada pendiente acá.</Typography>
  }

  return (
    <Stack spacing={2}>
      {cases?.map((reviewCase) => (
        <CaseCard key={reviewCase.id} reviewCase={reviewCase} action={action} />
      ))}
    </Stack>
  )
}

/** Esperando protocolo no es un problema todavía (doc 06 §3): solo se lista. */
function WaitingList() {
  const { data: results } = useQuery({ queryKey: ['waiting'], queryFn: api.waitingResults })

  return (
    <Paper variant="outlined">
      <Table size="small">
        <TableHead>
          <TableRow>
            <TableCell>PID-5</TableCell>
            <TableCell>Prueba</TableCell>
            <TableCell>Valor</TableCell>
            <TableCell>Muestra</TableCell>
            <TableCell>Llegó</TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          {results?.map((result) => (
            <TableRow key={result.id}>
              <TableCell>{result.identification}</TableCell>
              <TableCell>{result.testName}</TableCell>
              <TableCell>
                {result.value} {result.unit}
              </TableCell>
              <TableCell>{result.sampleNumber}</TableCell>
              <TableCell>{formatDateTime(result.receivedAt)}</TableCell>
            </TableRow>
          ))}
          {results?.length === 0 && (
            <TableRow>
              <TableCell colSpan={5}>No hay resultados esperando su protocolo.</TableCell>
            </TableRow>
          )}
        </TableBody>
      </Table>
    </Paper>
  )
}

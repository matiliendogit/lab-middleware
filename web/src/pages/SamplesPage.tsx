import PriorityHighIcon from '@mui/icons-material/PriorityHigh'
import Alert from '@mui/material/Alert'
import Chip from '@mui/material/Chip'
import Link from '@mui/material/Link'
import Paper from '@mui/material/Paper'
import Stack from '@mui/material/Stack'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableHead from '@mui/material/TableHead'
import TableRow from '@mui/material/TableRow'
import { useQuery } from '@tanstack/react-query'
import { Link as RouterLink } from 'react-router'
import { api, type ResultDto } from '../api/endpoints'
import { formatDateTime } from '../format'

/**
 * Las muestras tal como las ve el equipo (doc 07 §2.4), para comparar con su pantalla: por OBR-3, con PID-5
 * completo (R32), en orden de llegada (R29).
 */
export default function SamplesPage() {
  const { data: samples, error } = useQuery({ queryKey: ['samples'], queryFn: api.samples })

  return (
    <Stack spacing={2}>
      {error && <Alert severity="error">{error.message}</Alert>}
      <Paper variant="outlined">
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>Muestra</TableCell>
              <TableCell>PID-5</TableCell>
              <TableCell>Tipo</TableCell>
              <TableCell>Hora del equipo</TableCell>
              <TableCell>Llegó</TableCell>
              <TableCell>Resultados</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {samples?.map((sample) => (
              <TableRow key={sample.id} sx={{ verticalAlign: 'top' }}>
                <TableCell>
                  <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                    <span>{sample.sampleNumber}</span>
                    {sample.results.some((result) => result.isUrgent) && (
                      <Chip size="small" color="error" icon={<PriorityHighIcon />} label="Urgente" />
                    )}
                  </Stack>
                </TableCell>
                <TableCell>{sample.identification}</TableCell>
                <TableCell>{sample.results[0]?.sampleType ?? '—'}</TableCell>
                <TableCell>{sample.sampleTime}</TableCell>
                <TableCell>{formatDateTime(sample.createdAt)}</TableCell>
                <TableCell>
                  {sample.results.map((result) => (
                    <SampleResultLine key={result.id} result={result} />
                  ))}
                </TableCell>
              </TableRow>
            ))}
            {samples?.length === 0 && (
              <TableRow>
                <TableCell colSpan={6}>Todavía no llegaron muestras.</TableCell>
              </TableRow>
            )}
          </TableBody>
        </Table>
      </Paper>
    </Stack>
  )
}

/** Un resultado de la muestra: el valor del equipo y a qué protocolo quedó asignado. */
function SampleResultLine({ result }: { result: ResultDto }) {
  return (
    <div>
      {result.testName}: {result.originalValue} {result.unit} ·{' '}
      {result.assignedProtocolNumber ? (
        <Link component={RouterLink} to={`/protocolos/${result.assignedProtocolNumber}`}>
          Protocolo {result.assignedProtocolNumber}
        </Link>
      ) : (
        'Sin asignar'
      )}
    </div>
  )
}

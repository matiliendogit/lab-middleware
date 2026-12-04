import Alert from '@mui/material/Alert'
import Paper from '@mui/material/Paper'
import Stack from '@mui/material/Stack'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableHead from '@mui/material/TableHead'
import TableRow from '@mui/material/TableRow'
import Typography from '@mui/material/Typography'
import { useQuery } from '@tanstack/react-query'
import { api } from '../api/endpoints'
import { formatDateTime } from '../format'

/** Los controles de calidad (doc 07 §2.5): solo lectura, nunca se asignan a un protocolo (R15, R35). */
export default function ControlsPage() {
  const { data: controls, error } = useQuery({ queryKey: ['controls'], queryFn: api.controls })

  return (
    <Stack spacing={2}>
      <Typography variant="body2" color="text.secondary">
        Lo que el equipo mandó como control (MSH-16 = 2). Solo para consulta; el seguimiento de controles es una fase futura.
      </Typography>
      {error && <Alert severity="error">{error.message}</Alert>}
      <Paper variant="outlined">
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>Prueba</TableCell>
              <TableCell>Control</TableCell>
              <TableCell>Lote</TableCell>
              <TableCell>Vence</TableCell>
              <TableCell>Nivel</TableCell>
              <TableCell>Media</TableCell>
              <TableCell>DE</TableCell>
              <TableCell>Resultado</TableCell>
              <TableCell>Unidad</TableCell>
              <TableCell>Hora del equipo</TableCell>
              <TableCell>Llegó</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {controls?.map((control) => (
              <TableRow key={control.id}>
                <TableCell>
                  {control.testName} ({control.testCode})
                </TableCell>
                <TableCell>{control.controlName}</TableCell>
                <TableCell>{control.lot}</TableCell>
                <TableCell>{control.expiration}</TableCell>
                <TableCell>{control.level}</TableCell>
                <TableCell>{control.mean}</TableCell>
                <TableCell>{control.standardDeviation}</TableCell>
                <TableCell>
                  <strong>{control.result}</strong>
                </TableCell>
                <TableCell>{control.unit}</TableCell>
                <TableCell>{control.controlTime}</TableCell>
                <TableCell>{formatDateTime(control.receivedAt)}</TableCell>
              </TableRow>
            ))}
            {controls?.length === 0 && (
              <TableRow>
                <TableCell colSpan={11}>Todavía no llegaron controles.</TableCell>
              </TableRow>
            )}
          </TableBody>
        </Table>
      </Paper>
    </Stack>
  )
}

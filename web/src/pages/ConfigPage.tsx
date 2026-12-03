import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import Dialog from '@mui/material/Dialog'
import DialogActions from '@mui/material/DialogActions'
import DialogContent from '@mui/material/DialogContent'
import DialogTitle from '@mui/material/DialogTitle'
import MenuItem from '@mui/material/MenuItem'
import Paper from '@mui/material/Paper'
import Select from '@mui/material/Select'
import Stack from '@mui/material/Stack'
import Switch from '@mui/material/Switch'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableHead from '@mui/material/TableHead'
import TableRow from '@mui/material/TableRow'
import Typography from '@mui/material/Typography'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { api, type MappingDto, type Schemas } from '../api/endpoints'
import { useApiAction } from '../api/useApiAction'
import ActionFeedback from '../components/ActionFeedback'
import { testKindLabels } from '../labels'

// Los decimales que acepta el backend (MappingStore.MaximumDecimals). "Sin redondeo" manda null.
const decimalOptions = [0, 1, 2, 3, 4, 5, 6]
const NoDecimals = 'none'

/** Un cambio del mapeo que espera la confirmación del operador. */
interface PendingChange {
  mapping: MappingDto
  update: Schemas['MappingUpdateRequest']
}

/**
 * La configuración (doc 07 §2.6). Del mapeo se editan la variante activa (D22) y los decimales (R25); equipo y
 * carpeta dependen de la PC y van en appsettings (D29), así que acá solo se muestran.
 */
export default function ConfigPage() {
  const { data: config, error } = useQuery({ queryKey: ['config'], queryFn: api.config })
  const action = useApiAction()
  const [pending, setPending] = useState<PendingChange | null>(null)

  if (error) {
    return <Alert severity="error">{error.message}</Alert>
  }

  if (!config) {
    return null
  }

  function confirmPending() {
    if (pending) {
      const { mapping, update } = pending
      action.mutate(() => api.updateMapping(mapping.testCode, update))
    }
    setPending(null)
  }

  return (
    <Stack spacing={2}>
      <Paper variant="outlined" sx={{ p: 2 }}>
        <Typography variant="h6" component="h2" gutterBottom>
          Equipo y carpeta de PDF
        </Typography>
        <Typography variant="body2">
          <strong>Escucha en:</strong> {config.deviceListenAddress}:{config.deviceListenPort ?? '—'} ·{' '}
          <strong>IP autorizadas:</strong> {config.deviceAllowedAddresses.join(', ')}
        </Typography>
        <Typography variant="body2">
          <strong>Carpeta de PDF:</strong> {config.pdfFolder} · <strong>Sondeo cada</strong> {config.pdfPollIntervalSeconds} s ·{' '}
          <strong>Esperando protocolo pasa a sin asignar a los</strong> {config.awaitingProtocolTimeoutMinutes} min
        </Typography>
        <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>
          Estos datos dependen de la PC: se cambian en appsettings y se reinicia el servicio.
        </Typography>
      </Paper>

      <Typography variant="h6" component="h2">
        Mapeo de pruebas
      </Typography>
      <ActionFeedback action={action} />
      <Paper variant="outlined">
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>Código</TableCell>
              <TableCell>Prueba del equipo</TableCell>
              <TableCell>Variante</TableCell>
              <TableCell>Tipo</TableCell>
              <TableCell>Práctica LIS</TableCell>
              <TableCell>Verificado</TableCell>
              <TableCell>Activa</TableCell>
              <TableCell>Decimales</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {config.mappings.map((mapping) => (
              <TableRow key={mapping.testCode} hover>
                <TableCell>{mapping.testCode}</TableCell>
                <TableCell>{mapping.testName}</TableCell>
                <TableCell>{mapping.variant ?? '—'}</TableCell>
                <TableCell>{testKindLabels[mapping.kind]}</TableCell>
                <TableCell>
                  {mapping.practiceCode}
                  {mapping.panelItem && ` · ${mapping.panelItem}`}
                </TableCell>
                <TableCell>
                  {mapping.isVerified ? <Chip size="small" color="success" label="Sí" /> : <Chip size="small" color="warning" label="A verificar" />}
                </TableCell>
                <TableCell>
                  <Switch
                    size="small"
                    checked={mapping.isActive}
                    slotProps={{ input: { 'aria-label': `Activa ${mapping.testCode}` } }}
                    onChange={(event) => setPending({ mapping, update: { isActive: event.target.checked, decimals: mapping.decimals } })}
                  />
                </TableCell>
                <TableCell>
                  <Select
                    size="small"
                    variant="standard"
                    value={mapping.decimals === null ? NoDecimals : String(mapping.decimals)}
                    inputProps={{ 'aria-label': `Decimales ${mapping.testCode}` }}
                    onChange={(event) => {
                      const decimals = event.target.value === NoDecimals ? null : Number(event.target.value)
                      setPending({ mapping, update: { isActive: mapping.isActive, decimals } })
                    }}
                  >
                    <MenuItem value={NoDecimals}>Como llega</MenuItem>
                    {decimalOptions.map((option) => (
                      <MenuItem key={option} value={String(option)}>
                        {option}
                      </MenuItem>
                    ))}
                  </Select>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </Paper>

      {pending && (
        <Dialog open onClose={() => setPending(null)} maxWidth="xs">
          <DialogTitle>¿Cambiar el mapeo de {pending.mapping.testName}?</DialogTitle>
          <DialogContent>
            <Typography>
              Activa: {pending.update.isActive ? 'sí' : 'no'} · Decimales: {pending.update.decimals ?? 'como llega'}.
            </Typography>
            <Typography color="text.secondary" sx={{ mt: 1 }}>
              El cambio afecta a todos los protocolos y hojas, no solo a los nuevos.
            </Typography>
          </DialogContent>
          <DialogActions>
            <Button onClick={() => setPending(null)}>Cancelar</Button>
            <Button variant="contained" onClick={confirmPending}>
              Confirmar
            </Button>
          </DialogActions>
        </Dialog>
      )}
    </Stack>
  )
}

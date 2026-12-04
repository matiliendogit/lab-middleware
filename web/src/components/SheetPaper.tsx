import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableHead from '@mui/material/TableHead'
import TableRow from '@mui/material/TableRow'
import Typography from '@mui/material/Typography'
import type { SheetDto } from '../api/endpoints'
import { formatDate, formatDateTime } from '../format'

/**
 * La hoja por protocolo tal como sale en papel (doc 07 §3.1): sin colores, porque se imprime en blanco y negro.
 * Cada renglón ya viene armado por el backend; acá solo se dibuja.
 */
export default function SheetPaper({ sheet }: { sheet: SheetDto }) {
  const header = sheet.header

  return (
    <Box sx={{ bgcolor: 'background.paper', border: 1, borderColor: 'divider', p: 3, maxWidth: 800, '@media print': { border: 0, p: 0 } }}>
      <Stack direction="row" sx={{ justifyContent: 'space-between' }}>
        <Typography variant="h6" component="h2">
          Protocolo {header.number}
        </Typography>
        <Typography>Fecha: {formatDate(header.date)}</Typography>
      </Stack>
      <Typography>
        Paciente: {header.patientName} · Edad: {header.ageText}
      </Typography>
      <Typography>
        Médico: {header.physician} · Obra social: {header.healthInsurance}
      </Typography>
      {header.freeTextLines.length > 0 && <Typography>Obs.: {header.freeTextLines.join(' ')}</Typography>}

      <Table size="small" sx={{ my: 2 }}>
        <TableHead>
          <TableRow>
            <TableCell>Determinación</TableCell>
            <TableCell>Resultado</TableCell>
            <TableCell>Unidad</TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          {sheet.lines.map((line, index) => (
            <TableRow key={index}>
              <TableCell sx={{ pl: line.isPanelItem ? 4 : undefined, fontWeight: line.kind === 'PanelTitle' ? 500 : undefined }}>
                {line.name}
              </TableCell>
              <TableCell>{line.kind === 'Value' ? <strong>{line.value}</strong> : line.value && `· ${line.value}`}</TableCell>
              <TableCell>{line.unit}</TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>

      {sheet.isPartial && (
        <Typography sx={{ fontWeight: 700 }}>
          PARCIAL: {sheet.pendingCount} determinación{sheet.pendingCount === 1 ? '' : 'es'} pendiente{sheet.pendingCount === 1 ? '' : 's'}
        </Typography>
      )}
      <Typography variant="body2">* valor modificado respecto del equipo (ver sistema)</Typography>
      <Typography variant="body2">Documento de trabajo. No es un informe validado.</Typography>
      <Typography variant="body2">
        {sheet.version === null ? 'Vista previa, sin imprimir' : `Generado ${formatDateTime(sheet.generatedAt)} · versión ${sheet.version}`}
      </Typography>
    </Box>
  )
}

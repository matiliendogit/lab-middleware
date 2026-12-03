import Chip from '@mui/material/Chip'
import Link from '@mui/material/Link'
import Paper from '@mui/material/Paper'
import Stack from '@mui/material/Stack'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableRow from '@mui/material/TableRow'
import Typography from '@mui/material/Typography'
import { Link as RouterLink } from 'react-router'
import type { CaseDto } from '../api/endpoints'
import type { useApiAction } from '../api/useApiAction'
import { formatDateTime } from '../format'
import { caseTypeLabels } from '../labels'
import CaseActions from './CaseActions'

/** Un caso de la bandeja: qué pasó, los resultados en juego y lo que se propone, con sus motivos (doc 06 §4). */
export default function CaseCard({ reviewCase, action }: { reviewCase: CaseDto; action: ReturnType<typeof useApiAction> }) {
  const suggestions = reviewCase.proposal?.suggestions ?? []

  return (
    <Paper variant="outlined" sx={{ p: 2 }}>
      <Stack spacing={1}>
        <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
          <Chip size="small" color="warning" variant="outlined" label={caseTypeLabels[reviewCase.type]} />
          <Typography variant="body2" color="text.secondary">
            {formatDateTime(reviewCase.createdAt)}
          </Typography>
          {reviewCase.protocolNumber && (
            <Link component={RouterLink} to={`/protocolos/${reviewCase.protocolNumber}`}>
              Protocolo {reviewCase.protocolNumber}
            </Link>
          )}
        </Stack>
        <Typography>{reviewCase.reason}</Typography>
        {reviewCase.results.length > 0 && (
          <Table size="small">
            <TableBody>
              {reviewCase.results.map((result) => (
                <TableRow key={result.id}>
                  <TableCell>{result.identification}</TableCell>
                  <TableCell>{result.testName}</TableCell>
                  <TableCell>
                    {result.value} {result.unit}
                  </TableCell>
                  <TableCell>Muestra {result.sampleNumber}</TableCell>
                  <TableCell>{result.assignedProtocolNumber ? `Asignado a ${result.assignedProtocolNumber}` : 'Sin asignar'}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
        {suggestions.length > 0 && (
          <Typography variant="body2">
            Sugeridos:{' '}
            {suggestions.map((suggestion) => `${suggestion.number} (${suggestion.reasons.join(', ')})`).join(' · ')}
          </Typography>
        )}
        <CaseActions reviewCase={reviewCase} action={action} />
      </Stack>
    </Paper>
  )
}

import Chip from '@mui/material/Chip'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { useQuery } from '@tanstack/react-query'
import { api, type ResultDto, type Schemas } from '../api/endpoints'
import { formatDateTime } from '../format'

const reasonLabels: Record<Schemas['EditReason'], string> = {
  ManualDilution: 'Factor de dilución',
  Correction: 'Corrección',
  Doubtful: 'Marcado dudoso',
  DoubtfulRemoved: 'Se quitó dudoso',
  RestoredOriginal: 'Vuelta al valor del equipo',
}

/** Lo original siempre a un clic (R33, R37): lo que mandó el equipo, la muestra, las horas y el historial. */
export default function ResultDetail({ result }: { result: ResultDto }) {
  const { data: history } = useQuery({ queryKey: ['history', result.id], queryFn: () => api.history(result.id) })

  return (
    <Stack spacing={1} sx={{ py: 1 }}>
      <Typography variant="body2">
        <strong>Prueba:</strong> {result.testName} ({result.testCode}){result.variant ? ` · ${result.variant}` : ''} ·{' '}
        <strong>Valor transmitido:</strong> {result.transmittedValue} · <strong>Valor del equipo:</strong> {result.originalValue}
        {result.dilutionFactor && ` · Factor ×${result.dilutionFactor}`}
      </Typography>
      <Typography variant="body2">
        <strong>PID-5:</strong> {result.identification} · <strong>Muestra:</strong> {result.sampleNumber} ({result.sampleType}) ·{' '}
        <strong>Hora del equipo:</strong> {result.sampleTime} · <strong>Llegó:</strong> {formatDateTime(result.receivedAt)}
        {result.dilutionText && ` · ${result.dilutionText} (propuesto ×${result.proposedDilutionFactor ?? '?'})`}
      </Typography>
      {result.automaticDilution === 'Yes' && <Chip size="small" color="warning" label="Dil. auto" sx={{ alignSelf: 'flex-start' }} />}
      {history && history.length > 0 && (
        <Stack spacing={0.5}>
          <Typography variant="subtitle2">Historial</Typography>
          {history.map((version) => (
            <Typography key={version.number} variant="body2" color="text.secondary">
              {version.number}. {formatDateTime(version.createdAt)} · {reasonLabels[version.reason]}
              {version.value !== null && ` · ${version.value}`}
              {version.note && ` · ${version.note}`}
            </Typography>
          ))}
        </Stack>
      )}
    </Stack>
  )
}

import Alert from '@mui/material/Alert'
import { ApiError } from '../api/client'
import type { useApiAction } from '../api/useApiAction'

/**
 * El resultado de la última acción: sus avisos, o por qué no se aplicó. Un 409 avisa que otro puesto cambió el
 * dato; la pantalla ya se volvió a leer (doc 07 §1: nunca se pisa en silencio).
 */
export default function ActionFeedback({ action }: { action: ReturnType<typeof useApiAction> }) {
  if (action.error) {
    const error = action.error
    const isConflict = error instanceof ApiError && error.isConflict
    return (
      <Alert severity={isConflict ? 'warning' : 'error'} onClose={() => action.reset()} sx={{ mb: 2 }}>
        {isConflict ? 'Otro puesto cambió este dato: se volvió a leer. ' : ''}
        {error.message}
      </Alert>
    )
  }

  const warnings = action.data?.warnings ?? []
  if (warnings.length > 0) {
    return (
      <Alert severity="warning" onClose={() => action.reset()} sx={{ mb: 2 }}>
        {warnings.join(' ')}
      </Alert>
    )
  }

  return null
}

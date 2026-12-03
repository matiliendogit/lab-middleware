import Button from '@mui/material/Button'
import Stack from '@mui/material/Stack'
import { useState } from 'react'
import { api, type CaseDto } from '../api/endpoints'
import type { useApiAction } from '../api/useApiAction'
import { acceptableCaseTypes } from '../labels'
import PromptDialog from './PromptDialog'

type Prompt = 'assignResult' | 'assignSample' | 'discard' | null

/**
 * Las decisiones sobre un caso (doc 07 §2.3). Qué se puede hacer lo valida el backend; acá solo se ofrecen los
 * botones que tienen sentido para el caso.
 */
export default function CaseActions({ reviewCase, action }: { reviewCase: CaseDto; action: ReturnType<typeof useApiAction> }) {
  const [prompt, setPrompt] = useState<Prompt>(null)
  const proposal = reviewCase.proposal
  const preselected = proposal?.preselectedProtocolNumber ?? proposal?.suggestions?.[0]?.number ?? ''
  const singleResult = reviewCase.determinationId === null && reviewCase.results.length === 1 ? reviewCase.results[0] : null
  const expectedVersion = reviewCase.version

  return (
    <Stack direction="row" spacing={1}>
      {singleResult && (
        <Button size="small" variant="contained" onClick={() => setPrompt('assignResult')}>
          Asignar a un protocolo
        </Button>
      )}
      {reviewCase.sampleId !== null && (
        <Button size="small" variant="contained" onClick={() => setPrompt('assignSample')}>
          Asignar la muestra
        </Button>
      )}
      {reviewCase.type === 'DilutionToConfirm' && (
        <Button size="small" variant="contained" onClick={() => action.mutate(() => api.confirmDilution(reviewCase.id, { expectedVersion, factor: null, note: null }))}>
          Confirmar factor
        </Button>
      )}
      {acceptableCaseTypes.includes(reviewCase.type) && (
        <Button size="small" variant="contained" onClick={() => action.mutate(() => api.accept(reviewCase.id, { expectedVersion, note: null }))}>
          Aceptar
        </Button>
      )}
      {reviewCase.determinationId === null && (
        <Button size="small" color="secondary" onClick={() => setPrompt('discard')}>
          Descartar
        </Button>
      )}
      {prompt === 'assignResult' && singleResult && (
        <PromptDialog
          title="Asignar el resultado"
          label="Número de protocolo"
          initialValue={preselected}
          onConfirm={(protocolNumber) =>
            action.mutate(() => api.assign(singleResult.id, { expectedAssignmentId: singleResult.assignmentId, protocolNumber }))
          }
          onClose={() => setPrompt(null)}
        />
      )}
      {prompt === 'assignSample' && reviewCase.sampleId !== null && (
        <PromptDialog
          title="Asignar la muestra entera"
          label="Número de protocolo"
          initialValue={preselected}
          onConfirm={(protocolNumber) => action.mutate(() => api.assignSample(reviewCase.sampleId!, { protocolNumber }))}
          onClose={() => setPrompt(null)}
        />
      )}
      {prompt === 'discard' && (
        <PromptDialog
          title="Descartar el caso"
          label="Motivo"
          onConfirm={(reason) => action.mutate(() => api.discard(reviewCase.id, { expectedVersion, reason }))}
          onClose={() => setPrompt(null)}
        />
      )}
    </Stack>
  )
}

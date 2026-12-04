import MoreVertIcon from '@mui/icons-material/MoreVert'
import IconButton from '@mui/material/IconButton'
import Menu from '@mui/material/Menu'
import MenuItem from '@mui/material/MenuItem'
import { useState } from 'react'
import { api, type ResultDto } from '../api/endpoints'
import type { useApiAction } from '../api/useApiAction'
import PromptDialog from './PromptDialog'

type Prompt = 'correct' | 'unassign' | null

/**
 * Las acciones sobre un resultado (doc 07 §2.2): corregir, dudoso, volver al original y desasignar. Cada una manda
 * la versión que vio el operador; si otro puesto cambió algo antes, la API responde 409 (escenario 11).
 */
export default function ResultActions({ result, action }: { result: ResultDto; action: ReturnType<typeof useApiAction> }) {
  const [anchor, setAnchor] = useState<HTMLElement | null>(null)
  const [prompt, setPrompt] = useState<Prompt>(null)
  const expectedVersion = result.valueVersion

  function run(call: () => ReturnType<typeof api.correct>) {
    setAnchor(null)
    action.mutate(call)
  }

  function openPrompt(kind: Prompt) {
    setAnchor(null)
    setPrompt(kind)
  }

  return (
    <>
      <IconButton size="small" aria-label="Acciones" onClick={(event) => setAnchor(event.currentTarget)}>
        <MoreVertIcon />
      </IconButton>
      <Menu anchorEl={anchor} open={anchor !== null} onClose={() => setAnchor(null)}>
        <MenuItem onClick={() => openPrompt('correct')}>Corregir el valor</MenuItem>
        <MenuItem onClick={() => run(() => api.setDoubtful(result.id, { expectedVersion, isDoubtful: !result.isDoubtful, note: null }))}>
          {result.isDoubtful ? 'Quitar la marca de dudoso' : 'Marcar como dudoso'}
        </MenuItem>
        <MenuItem disabled={expectedVersion === 0} onClick={() => run(() => api.restore(result.id, { expectedVersion, note: null }))}>
          Volver al valor del equipo
        </MenuItem>
        <MenuItem disabled={result.assignmentId === null} onClick={() => openPrompt('unassign')}>
          Desasignar
        </MenuItem>
      </Menu>
      {prompt === 'correct' && (
        <PromptDialog
          title={`Corregir ${result.testName}`}
          label="Valor correcto"
          onConfirm={(value) => action.mutate(() => api.correct(result.id, { expectedVersion, value, note: null }))}
          onClose={() => setPrompt(null)}
        />
      )}
      {prompt === 'unassign' && result.assignmentId !== null && (
        <PromptDialog
          title={`Desasignar ${result.testName}`}
          label="Motivo (opcional)"
          optional
          onConfirm={(reason) =>
            action.mutate(() => api.unassign(result.id, { expectedAssignmentId: result.assignmentId!, reason: reason || null }))
          }
          onClose={() => setPrompt(null)}
        />
      )}
    </>
  )
}

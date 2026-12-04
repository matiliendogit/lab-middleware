import Button from '@mui/material/Button'
import Dialog from '@mui/material/Dialog'
import DialogActions from '@mui/material/DialogActions'
import DialogContent from '@mui/material/DialogContent'
import DialogTitle from '@mui/material/DialogTitle'
import TextField from '@mui/material/TextField'
import { useState } from 'react'

interface PromptDialogProps {
  title: string
  label: string
  initialValue?: string
  /** Si el texto puede quedar vacío (por ejemplo, un motivo opcional). */
  optional?: boolean
  onConfirm: (value: string) => void
  onClose: () => void
}

/**
 * Pide un texto para una acción: un factor, un valor corregido, un protocolo, un motivo. Lo que se tipea va tal
 * cual a la API, que lo lee y lo valida (regla 4: el front no convierte números).
 */
export default function PromptDialog({ title, label, initialValue = '', optional = false, onConfirm, onClose }: PromptDialogProps) {
  const [value, setValue] = useState(initialValue)
  const canConfirm = optional || value.trim().length > 0

  function confirm() {
    onConfirm(value.trim())
    onClose()
  }

  return (
    <Dialog open onClose={onClose} fullWidth maxWidth="xs">
      <DialogTitle>{title}</DialogTitle>
      <DialogContent>
        <TextField
          autoFocus
          fullWidth
          margin="dense"
          label={label}
          value={value}
          onChange={(event) => setValue(event.target.value)}
          onKeyDown={(event) => {
            if (event.key === 'Enter' && canConfirm) {
              confirm()
            }
          }}
        />
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>Cancelar</Button>
        <Button variant="contained" disabled={!canConfirm} onClick={confirm}>
          Aceptar
        </Button>
      </DialogActions>
    </Dialog>
  )
}

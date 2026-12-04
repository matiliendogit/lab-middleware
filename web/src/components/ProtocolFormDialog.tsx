import Autocomplete from '@mui/material/Autocomplete'
import Button from '@mui/material/Button'
import Dialog from '@mui/material/Dialog'
import DialogActions from '@mui/material/DialogActions'
import DialogContent from '@mui/material/DialogContent'
import DialogTitle from '@mui/material/DialogTitle'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { api, type OrderPatient, type PracticeDto, type ProtocolDetailDto } from '../api/endpoints'
import { useApiAction } from '../api/useApiAction'
import { todayIsoDate } from '../format'
import ActionFeedback from './ActionFeedback'

const emptyPatient: OrderPatient = { name: '', ageText: '', physician: '', healthInsurance: '' }

function isSamePatient(a: OrderPatient, b: OrderPatient): boolean {
  return a.name === b.name && a.ageText === b.ageText && a.physician === b.physician && a.healthInsurance === b.healthInsurance
}

interface ProtocolFormDialogProps {
  /** El protocolo a editar; sin él, se crea uno a mano (doc 06 §H9b). */
  protocol?: ProtocolDetailDto
  /** Se llama con el número que quedó, para ir a su detalle. */
  onSaved: (number: string) => void
  onClose: () => void
}

/**
 * Crea un protocolo a mano (cuando el PDF no existe) o corrige el número y el paciente de uno existente. Qué vale
 * lo decide el backend: número único (D27), solo dígitos, al menos una práctica.
 */
export default function ProtocolFormDialog({ protocol, onSaved, onClose }: ProtocolFormDialogProps) {
  const isEditing = protocol !== undefined
  const [number, setNumber] = useState(protocol?.number ?? '')
  const [patient, setPatient] = useState<OrderPatient>(protocol?.patient ?? emptyPatient)
  const [date, setDate] = useState(todayIsoDate())
  const [practices, setPractices] = useState<PracticeDto[]>([])
  const { data: config } = useQuery({ queryKey: ['config'], queryFn: api.config, enabled: !isEditing })
  const action = useApiAction()

  function setPatientField(field: keyof OrderPatient, value: string) {
    setPatient({ ...patient, [field]: value })
  }

  function save() {
    const trimmedNumber = number.trim()
    // Al editar, el paciente va solo si cambió: así la auditoría no registra cambios que no hubo.
    const call = isEditing
      ? () => api.editProtocol(protocol.id, { expectedVersion: protocol.version, number: trimmedNumber, patient: isSamePatient(patient, protocol.patient) ? null : patient })
      : () => api.createProtocol({ number: trimmedNumber, date, patient, practices: practices.map(({ code, name }) => ({ code, name })) })
    action.mutate(call, { onSuccess: () => onSaved(trimmedNumber) })
  }

  return (
    <Dialog open onClose={onClose} fullWidth maxWidth="sm">
      <DialogTitle>{isEditing ? `Editar el protocolo ${protocol.number}` : 'Crear un protocolo a mano'}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ pt: 1 }}>
          <ActionFeedback action={action} />
          <Stack direction="row" spacing={2}>
            <TextField autoFocus label="Número de protocolo" value={number} onChange={(event) => setNumber(event.target.value)} />
            {!isEditing && (
              <TextField
                type="date"
                label="Fecha"
                value={date}
                onChange={(event) => setDate(event.target.value)}
                slotProps={{ inputLabel: { shrink: true } }}
              />
            )}
          </Stack>
          <TextField label="Paciente" value={patient.name} onChange={(event) => setPatientField('name', event.target.value)} />
          <Stack direction="row" spacing={2}>
            <TextField label="Edad" value={patient.ageText} onChange={(event) => setPatientField('ageText', event.target.value)} />
            <TextField label="Médico" value={patient.physician} onChange={(event) => setPatientField('physician', event.target.value)} />
            <TextField
              label="Obra social"
              value={patient.healthInsurance}
              onChange={(event) => setPatientField('healthInsurance', event.target.value)}
            />
          </Stack>
          {!isEditing && (
            <Autocomplete
              multiple
              options={config?.practices ?? []}
              value={practices}
              onChange={(_, value) => setPractices(value)}
              getOptionLabel={(practice) => `${practice.code} · ${practice.name}`}
              isOptionEqualToValue={(option, value) => option.code === value.code}
              renderInput={(params) => <TextField {...params} label="Prácticas pedidas" />}
            />
          )}
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>Cancelar</Button>
        <Button variant="contained" disabled={number.trim() === '' || action.isPending} onClick={save}>
          {isEditing ? 'Guardar' : 'Crear'}
        </Button>
      </DialogActions>
    </Dialog>
  )
}

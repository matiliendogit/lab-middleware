import PrintIcon from '@mui/icons-material/Print'
import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Link from '@mui/material/Link'
import Stack from '@mui/material/Stack'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { flushSync } from 'react-dom'
import { Link as RouterLink, useParams } from 'react-router'
import { api, type SheetDto } from '../api/endpoints'
import SheetPaper from '../components/SheetPaper'
import { formatDateTime } from '../format'

/**
 * La hoja por protocolo (doc 07 §3). "Imprimir" registra la impresión y su versión en el backend, y después abre
 * el diálogo del navegador: desde ahí se imprime o se guarda como PDF (Q10).
 */
export default function ProtocolSheetPage() {
  const { number = '' } = useParams()
  const queryClient = useQueryClient()
  const { data: preview, error } = useQuery({ queryKey: ['sheet', number], queryFn: () => api.sheet(number) })
  const [printed, setPrinted] = useState<SheetDto | null>(null)
  const print = useMutation({
    mutationFn: () => api.print(number),
    onSuccess: (sheet) => {
      // Primero se dibuja la hoja con su versión y después se abre el diálogo; al cerrarlo, vuelve la vista previa.
      flushSync(() => setPrinted(sheet))
      window.print()
      setPrinted(null)
    },
    onSettled: () => queryClient.invalidateQueries(),
  })

  if (error) {
    return <Alert severity="error">{error.message}</Alert>
  }

  if (!preview) {
    return null
  }

  const lastPrint = preview.lastPrint
  return (
    <Stack spacing={2}>
      <Stack direction="row" spacing={2} sx={{ alignItems: 'center', displayPrint: 'none' }}>
        <Button variant="contained" startIcon={<PrintIcon />} disabled={print.isPending} onClick={() => print.mutate()}>
          Imprimir
        </Button>
        <Link component={RouterLink} to={`/protocolos/${number}`}>
          Volver al protocolo
        </Link>
      </Stack>
      {print.error && (
        <Alert severity="error" sx={{ displayPrint: 'none' }}>
          {print.error.message}
        </Alert>
      )}
      {preview.changedSincePrint && lastPrint && (
        <Alert severity="warning" sx={{ displayPrint: 'none' }}>
          Cambió desde la impresión (versión {lastPrint.version}, {formatDateTime(lastPrint.printedAt)}).
        </Alert>
      )}
      <SheetPaper sheet={printed ?? preview} />
    </Stack>
  )
}

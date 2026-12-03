import KeyboardArrowDownIcon from '@mui/icons-material/KeyboardArrowDown'
import KeyboardArrowUpIcon from '@mui/icons-material/KeyboardArrowUp'
import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Checkbox from '@mui/material/Checkbox'
import Chip from '@mui/material/Chip'
import IconButton from '@mui/material/IconButton'
import TableCell from '@mui/material/TableCell'
import TableRow from '@mui/material/TableRow'
import { Fragment, useState } from 'react'
import { api, type DeterminationDto, type ResultDto } from '../api/endpoints'
import type { useApiAction } from '../api/useApiAction'
import { acceptableCaseTypes, caseTypeLabels } from '../labels'
import ResultActions from './ResultActions'
import ResultDetail from './ResultDetail'
import StateChip from './StateChip'
import { determinationChip } from './stateLook'

interface DeterminationRowsProps {
  determination: DeterminationDto
  selectedIds: number[]
  onToggle: (result: ResultDto) => void
  action: ReturnType<typeof useApiAction>
}

/** Una determinación del protocolo: sus resultados (varios si hay un duplicado, R18) y sus casos abiertos. */
export default function DeterminationRows({ determination, selectedIds, onToggle, action }: DeterminationRowsProps) {
  const [expandedId, setExpandedId] = useState<number | null>(null)
  const name = determination.panelItem ? `${determination.practiceName} – ${determination.panelItem}` : determination.practiceName
  const isDuplicate = determination.results.length > 1

  function choose(result: ResultDto) {
    const body = { expectedVersion: determination.version, resultId: result.id, factor: null, note: null }
    action.mutate(() => api.choose(determination.id, body))
  }

  if (determination.results.length === 0) {
    return (
      <TableRow>
        <TableCell padding="checkbox" />
        <TableCell>{name}</TableCell>
        <TableCell>—</TableCell>
        <TableCell />
        <TableCell>
          <StateChip look={determinationChip(determination.state)} />
        </TableCell>
        <TableCell />
      </TableRow>
    )
  }

  return (
    <>
      {determination.results.map((result, index) => (
        <Fragment key={result.id}>
          <TableRow hover>
            <TableCell padding="checkbox">
              <Checkbox size="small" checked={selectedIds.includes(result.id)} onChange={() => onToggle(result)} />
            </TableCell>
            <TableCell>{index === 0 ? name : ''}</TableCell>
            <TableCell>
              {result.value}
              {result.hasMark && ' ✎'}
              {result.isDoubtful && <Chip size="small" color="warning" variant="outlined" label="Dudoso" sx={{ ml: 1 }} />}
              {result.isChosen && <Chip size="small" color="success" variant="outlined" label="Elegido" sx={{ ml: 1 }} />}
              {isDuplicate && !result.isChosen && (
                <Button size="small" sx={{ ml: 1 }} onClick={() => choose(result)}>
                  Elegir
                </Button>
              )}
            </TableCell>
            <TableCell>{result.unit}</TableCell>
            <TableCell>{index === 0 && <StateChip look={determinationChip(determination.state)} />}</TableCell>
            <TableCell align="right">
              <ResultActions result={result} action={action} />
              <IconButton
                size="small"
                aria-label="Ver el detalle"
                onClick={() => setExpandedId(expandedId === result.id ? null : result.id)}
              >
                {expandedId === result.id ? <KeyboardArrowUpIcon /> : <KeyboardArrowDownIcon />}
              </IconButton>
            </TableCell>
          </TableRow>
          {expandedId === result.id && (
            <TableRow>
              <TableCell colSpan={6}>
                <ResultDetail result={result} />
              </TableCell>
            </TableRow>
          )}
        </Fragment>
      ))}
      {determination.openCases.map((openCase) => (
        <TableRow key={openCase.id}>
          <TableCell colSpan={6}>
            <Alert
              severity="warning"
              action={
                <>
                  {openCase.type === 'DilutionToConfirm' && (
                    <Button
                      size="small"
                      onClick={() =>
                        action.mutate(() => api.confirmDilution(openCase.id, { expectedVersion: openCase.version, factor: null, note: null }))
                      }
                    >
                      Confirmar factor
                    </Button>
                  )}
                  {acceptableCaseTypes.includes(openCase.type) && (
                    <Button size="small" onClick={() => action.mutate(() => api.accept(openCase.id, { expectedVersion: openCase.version, note: null }))}>
                      Aceptar
                    </Button>
                  )}
                </>
              }
            >
              {caseTypeLabels[openCase.type]}: {openCase.reason}
            </Alert>
          </TableCell>
        </TableRow>
      ))}
    </>
  )
}

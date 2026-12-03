import BlockIcon from '@mui/icons-material/Block'
import CheckCircleIcon from '@mui/icons-material/CheckCircle'
import HelpIcon from '@mui/icons-material/Help'
import HourglassEmptyIcon from '@mui/icons-material/HourglassEmpty'
import ReportProblemIcon from '@mui/icons-material/ReportProblem'
import Chip from '@mui/material/Chip'
import type { ReactElement } from 'react'
import type { ChipIcon, ChipLook } from './stateLook'

const icons: Record<ChipIcon, ReactElement> = {
  received: <CheckCircleIcon />,
  review: <ReportProblemIcon />,
  waiting: <HourglassEmptyIcon />,
  other: <BlockIcon />,
  unknown: <HelpIcon />,
}

/** Un estado con color, texto e ícono (doc 07 §1.1: el color nunca va solo). */
export default function StateChip({ look }: { look: ChipLook }) {
  return <Chip size="small" variant="outlined" color={look.color} icon={icons[look.icon]} label={look.label} />
}

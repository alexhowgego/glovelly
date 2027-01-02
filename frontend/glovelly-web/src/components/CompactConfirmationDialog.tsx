import { useEffect, useId, useRef } from 'react'
import type { ReactNode } from 'react'
import { createPortal } from 'react-dom'

type Props = {
  title: string
  description?: string
  children: ReactNode
  actions: ReactNode
  onCancel: () => void
  busy?: boolean
  returnFocus?: HTMLElement
  testId?: string
}

export function CompactConfirmationDialog({
  title, description, children, actions, onCancel, busy = false, returnFocus, testId,
}: Props) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const cancelRef = useRef<HTMLButtonElement>(null)
  const titleId = useId()
  const descriptionId = useId()

  useEffect(() => {
    const trigger = returnFocus ?? (document.activeElement instanceof HTMLElement ? document.activeElement : null)
    const dialog = dialogRef.current!
    dialog.showModal()
    cancelRef.current?.focus()
    return () => {
      dialog.close()
      if (trigger?.isConnected) trigger.focus({ preventScroll: true })
    }
  }, [returnFocus])

  return createPortal(
    <dialog
      ref={dialogRef}
      className="panel compact-confirmation-dialog"
      aria-labelledby={titleId}
      aria-describedby={description ? descriptionId : undefined}
      data-testid={testId}
      onCancel={event => {
        event.preventDefault()
        if (!busy) onCancel()
      }}
    >
      <h2 id={titleId}>{title}</h2>
      {description && <p id={descriptionId}>{description}</p>}
      {children}
      <div className="actions">
        <button ref={cancelRef} type="button" className="ghost-button" disabled={busy} onClick={onCancel}>Cancel</button>
        {actions}
      </div>
    </dialog>,
    document.body,
  )
}

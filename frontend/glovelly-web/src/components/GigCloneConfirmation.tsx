import { useId, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import type { Gig, GigCloneOptions } from '../types'
import { CompactConfirmationDialog } from './CompactConfirmationDialog'

type Props = {
  source: Gig
  trigger: HTMLButtonElement
  onCancel: () => void
  onClone: (id: string, options: GigCloneOptions) => Promise<boolean>
}

export function GigCloneConfirmation({ source, trigger, onCancel, onClone }: Props) {
  const formId = useId()
  const [title, setTitle] = useState(source.title)
  const [date, setDate] = useState(source.date)
  const [includeExpenses, setIncludeExpenses] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const submitting = useRef(false)

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (submitting.current) return

    submitting.current = true
    setBusy(true)
    setError('')
    try {
      if (await onClone(source.id, { title: title.trim(), date, includeExpenses })) onCancel()
    } catch (error) {
      setError(error instanceof Error ? error.message : 'Unable to clone gig.')
    } finally {
      submitting.current = false
      setBusy(false)
    }
  }

  return (
    <CompactConfirmationDialog
      title="Clone gig"
      description={`Create a new draft from ${source.title}.`}
      busy={busy}
      onCancel={onCancel}
      returnFocus={trigger}
      actions={<button type="submit" className="primary-button" form={formId} disabled={busy}>
        {busy ? 'Cloning gig…' : 'Clone gig'}
      </button>}
    >
      <form id={formId} className="confirmation-fields" onSubmit={submit}>
        <label>
          <span>New gig title</span>
          <input type="text" required pattern=".*\S.*" title="Enter a title." disabled={busy}
            value={title} onChange={event => setTitle(event.target.value)} />
        </label>
        <label>
          <span>New gig date</span>
          <input type="date" required max="9999-12-31" disabled={busy}
            value={date} onChange={event => setDate(event.target.value)} />
        </label>
        {source.expenses.length > 0 && (
          <div>
            <label className="checkbox-field">
              <input type="checkbox" checked={includeExpenses} disabled={busy}
                onChange={event => setIncludeExpenses(event.target.checked)} />
              <span>Copy expenses</span>
            </label>
            <p className="helper-text">Receipts and invoice links aren’t copied.</p>
          </div>
        )}
        {error && <p role="alert">{error}</p>}
      </form>
    </CompactConfirmationDialog>
  )
}

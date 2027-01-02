import { useState } from 'react'
import type { InvoiceActionDecision, InvoiceActionRequest } from '../hooks/useInvoiceActionConfirmation'
import type { EntitlementSnapshot } from '../types'
import { CompactConfirmationDialog } from './CompactConfirmationDialog'
import { InvoiceAllowanceNotice } from './InvoiceAllowanceNotice'

export function InvoiceActionConfirmation({ request, onFinish, entitlements, busy = false, error = '' }: {
  request: InvoiceActionRequest
  onFinish: (decision: InvoiceActionDecision | null) => void
  entitlements?: EntitlementSnapshot | null
  busy?: boolean
  error?: string
}) {
  const [completeLinkedGigs, setCompleteLinkedGigs] = useState(false)
  const publishing = request.action === 'publish'
  const willIssue = request.invoice.status === 'Draft'

  return <CompactConfirmationDialog
    title={`${publishing && !willIssue ? 'Publish' : 'Issue'} ${request.invoice.invoiceNumber}${publishing && willIssue ? ' and publish?' : '?'}`}
    description={publishing
      ? willIssue
        ? 'This invoice will be issued to remove DRAFT, then published to your connected Google Drive.'
        : 'Publish this invoice PDF to your connected Google Drive.'
      : 'This removes the DRAFT watermark. It does not send the invoice.'}
    busy={busy}
    onCancel={() => onFinish(null)}
    testId="invoice-issue-confirmation"
    actions={<button type="button" className="primary-button" data-testid="invoice-issue-confirm-button"
      disabled={busy || (willIssue && !request.invoice.hasBeenIssued && !request.invoice.firstIssuedUtc && entitlements?.invoiceIssuance.remaining === 0)}
      onClick={() => onFinish({ completeLinkedGigs })}>{publishing ? willIssue ? 'Issue and publish' : 'Publish invoice' : 'Issue invoice'}</button>}
  >
    {willIssue && <InvoiceAllowanceNotice invoice={request.invoice} entitlements={entitlements} />}
    {error && <p role="alert">{error}</p>}
    {willIssue && request.linkedGigCount > 0 && <label className="checkbox-field">
      <input type="checkbox" disabled={busy} checked={completeLinkedGigs} onChange={event => setCompleteLinkedGigs(event.target.checked)} />
      <span>Also mark {request.linkedGigCount === 1 ? 'the linked gig' : `${request.linkedGigCount} linked gigs`} as completed</span>
    </label>}
  </CompactConfirmationDialog>
}

import { useCallback, useEffect, useRef, useState } from 'react'
import { buildApiUrl, fetchWithSession, getResponseErrorMessage, isSessionExpiredError, throwIfSessionExpired } from '../api'
import type { StagingTestSession } from '../types'
import './StagingToolsModal.css'

const expiryKey = 'glovelly:staging-tools-preview:expires-at'
const twoHours = 2 * 60 * 60 * 1000
const displayTime = new Intl.DateTimeFormat('en-GB', {
  hour: '2-digit',
  minute: '2-digit',
  timeZone: 'Europe/London',
  timeZoneName: 'short',
})

const workers = [
  { name: 'Google Calendar sync', description: 'Send gig changes to Google Calendar.', interval: 5 },
  { name: 'Intake recovery', description: 'Pick up pending document and gig imports.', interval: 5 },
  { name: 'Business lifecycle', description: 'Process scheduled invoice and gig status updates.', interval: 15 },
]

async function requestSession(simulated: boolean, method: 'GET' | 'POST', signal: AbortSignal): Promise<StagingTestSession> {
  if (import.meta.env.DEV && simulated) {
    const now = Date.now()
    let expiry = Number(sessionStorage.getItem(expiryKey))
    if (method === 'POST' && expiry <= now) {
      expiry = now + twoHours
      sessionStorage.setItem(expiryKey, String(expiry))
    }
    return { expiresAt: expiry > now ? new Date(expiry).toISOString() : null, serverTime: new Date(now).toISOString() }
  }

  const response = await fetchWithSession(buildApiUrl('/app/staging-test-session'), { method, signal })
  throwIfSessionExpired(response)
  if (!response.ok) {
    throw new Error(await getResponseErrorMessage(response, 'Could not check the test session. Try again.'))
  }
  return await response.json() as StagingTestSession
}

export default function StagingToolsModal({ simulated, onClose, onSessionExpired }: {
  simulated: boolean
  onClose: () => void
  onSessionExpired: (message: string) => void
}) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const request = useRef<AbortController | null>(null)
  const [session, setSession] = useState<StagingTestSession | null>(null)
  const [isBusy, setIsBusy] = useState(true)
  const [error, setError] = useState('')
  const expiresAt = session?.expiresAt

  const loadSession = useCallback(async (method: 'GET' | 'POST') => {
    if (request.current) return
    const controller = new AbortController()
    request.current = controller
    setIsBusy(true)
    setError('')
    setSession(null)

    try {
      const result = await requestSession(simulated, method, controller.signal)
      if (!controller.signal.aborted) setSession(result)
    } catch (failure) {
      if (controller.signal.aborted) return
      if (isSessionExpiredError(failure)) onSessionExpired('Sign in again to continue.')
      else setError(failure instanceof Error ? failure.message : 'Could not check the test session. Try again.')
    } finally {
      if (!controller.signal.aborted) {
        request.current = null
        setIsBusy(false)
      }
    }
  }, [onSessionExpired, simulated])

  useEffect(() => {
    const dialog = dialogRef.current!
    const trigger = document.activeElement
    dialog.showModal()
    return () => {
      dialog.close()
      if (trigger instanceof HTMLElement && trigger.isConnected) {
        trigger.focus({ preventScroll: true })
      }
    }
  }, [])

  useEffect(() => {
    void loadSession('GET')
    return () => {
      request.current?.abort()
      request.current = null
    }
  }, [loadSession])

  useEffect(() => {
    if (!session?.expiresAt) return

    const remaining = Date.parse(session.expiresAt) - Date.parse(session.serverTime)
    const timer = window.setTimeout(() => void loadSession('GET'), Math.max(0, remaining))
    return () => window.clearTimeout(timer)
  }, [loadSession, session])

  return (
    <dialog
      ref={dialogRef}
      className="settings-modal panel staging-tools-panel"
      aria-labelledby="staging-tools-title"
      aria-describedby="staging-tools-description"
      onCancel={(event) => {
        event.preventDefault()
        onClose()
      }}
    >
      <div className="panel-heading">
        <div>
          <p className="section-label">{simulated ? 'Local preview' : 'Staging'}</p>
          <h2 id="staging-tools-title">Staging tools</h2>
        </div>
        <button className="ghost-button" type="button" onClick={onClose}>Close</button>
      </div>
      <p id="staging-tools-description">
        {simulated ? 'This preview doesn’t start any cloud jobs.' : 'Scheduled background jobs only run during a test session.'}
        {' '}<a href="https://handbook.glovelly.net/uat/staging-worker-sessions.html">Testing on staging</a>
      </p>

      <section className="settings-section" aria-labelledby="test-session-title">
        <div className="staging-tools-session">
          <div>
            <h3 id="test-session-title">Test session</h3>
            <div role="status">
              {isBusy ? <p>Checking test session…</p> : error ? <p>{error}</p> : expiresAt ? (
                <>
                  <strong>
                    Active until <time dateTime={expiresAt}>{displayTime.format(new Date(expiresAt))}</time>
                  </strong>
                  <p>You can return to Glovelly and test as usual. The session ends automatically.</p>
                </>
              ) : (
                <>
                  <strong>Idle</strong>
                  <p>Start a two-hour session when your test needs a background job.</p>
                </>
              )}
            </div>
          </div>
          {error ? (
            <button className="ghost-button" type="button" onClick={() => void loadSession('GET')}>Try again</button>
          ) : (
            <button className="primary-button" type="button" disabled={isBusy || Boolean(expiresAt)}
              onClick={() => void loadSession('POST')}>Start test session</button>
          )}
        </div>
      </section>

      <section aria-labelledby="staging-workers-title">
        <h3 id="staging-workers-title">Background jobs</h3>
          <p>These jobs run on their normal schedules during the shared two-hour session.</p>
        <ul className="connected-services-grid staging-tools-workers">
          {workers.map((worker) => (
            <li className="connected-service-card" key={worker.name}>
              <div>
                <strong>{worker.name}</strong>
                <p>{worker.description}</p>
              </div>
              <span>{expiresAt || !session ? `Every ${worker.interval} min` : 'Paused'}</span>
            </li>
          ))}
        </ul>
      </section>
    </dialog>
  )
}

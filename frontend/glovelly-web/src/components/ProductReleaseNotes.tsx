import { useEffect, useId, useRef, useState } from 'react'
import { buildApiUrl, fetchWithSession } from '../api'

type ReleaseNotes = { version: string; notes: string }

function ReleaseNotesBody({ notes }: { notes: string }) {
  return notes.split(/\n{2,}/).map((block, index) => {
    const lines = block.split('\n')
    if (lines.every((line) => line.startsWith('- '))) {
      return <ul key={index}>{lines.map((line, lineIndex) => <li key={lineIndex}>{line.slice(2)}</li>)}</ul>
    }
    if (lines.length === 1 && block.startsWith('### ')) {
      return <h3 key={index}>{block.slice(4)}</h3>
    }
    return <p key={index}>{block}</p>
  })
}

export function ProductReleaseNotes({ version }: { version: string | null }) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const triggerRef = useRef<HTMLButtonElement>(null)
  const titleId = useId()
  const [open, setOpen] = useState(false)
  const [result, setResult] = useState<ReleaseNotes | 'unavailable' | null>(null)

  useEffect(() => {
    if (!version || !open || result !== null) return
    const controller = new AbortController()

    async function load() {
      try {
        const response = await fetchWithSession(buildApiUrl('/app/release-notes'), { signal: controller.signal })
        if (!response.ok) throw new Error('Release notes unavailable')
        const release = await response.json() as ReleaseNotes
        if (release.version !== version || typeof release.notes !== 'string' || !release.notes.trim()) {
          throw new Error('Release notes do not match the displayed version')
        }
        if (!controller.signal.aborted) setResult(release)
      } catch {
        if (!controller.signal.aborted) setResult('unavailable')
      }
    }

    void load()
    return () => controller.abort()
  }, [open, result, version])

  function closeNotes() {
    dialogRef.current?.close()
    setOpen(false)
    if (result === 'unavailable') setResult(null)
    triggerRef.current?.focus({ preventScroll: true })
  }

  return (
    <>
      <button ref={triggerRef} type="button" className="release-notes-trigger" aria-haspopup="dialog" onClick={() => {
        dialogRef.current?.showModal()
        setOpen(true)
      }}>What’s new</button>
      <dialog ref={dialogRef} className="panel product-release-notes" aria-labelledby={titleId}
        onCancel={event => { event.preventDefault(); closeNotes() }}>
        <h2 id={titleId}>What’s new</h2>
        {version ? <>
          <p>Glovelly {version}</p>
          {result === null && <p role="status">Loading release notes…</p>}
          {result === 'unavailable' && <p role="status">Release notes are temporarily unavailable.</p>}
          {result && result !== 'unavailable' && <ReleaseNotesBody notes={result.notes} />}
        </> : <>
          <h3>Release notes preview</h3>
          <p>Published notes for the running version appear here in production.</p>
        </>}
        <div className="actions">
          <button type="button" className="ghost-button" autoFocus onClick={closeNotes}>Close</button>
        </div>
      </dialog>
    </>
  )
}

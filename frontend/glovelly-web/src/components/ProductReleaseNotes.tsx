import { useEffect, useState } from 'react'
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

export function ProductReleaseNotes({ version }: { version: string }) {
  const [open, setOpen] = useState(false)
  const [result, setResult] = useState<ReleaseNotes | 'unavailable' | null>(null)

  useEffect(() => {
    if (!open || result !== null) return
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

  return (
    <details className="product-release-notes" onToggle={(event) => {
      setOpen(event.currentTarget.open)
      if (!event.currentTarget.open && result === 'unavailable') setResult(null)
    }}>
      <summary>What’s new</summary>
      {result === null && <p role="status">Loading release notes…</p>}
      {result === 'unavailable' && <p role="status">Release notes are temporarily unavailable.</p>}
      {result && result !== 'unavailable' && <ReleaseNotesBody notes={result.notes} />}
    </details>
  )
}

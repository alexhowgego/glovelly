// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ProductReleaseNotes } from './ProductReleaseNotes'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

function openNotes(version: string, response: Response) {
  const fetch = vi.fn().mockResolvedValue(response)
  vi.stubGlobal('fetch', fetch)
  const { container } = render(<ProductReleaseNotes version={version} />)
  const details = container.querySelector('details')!
  expect(fetch).not.toHaveBeenCalled()
  details.open = true
  fireEvent(details, new Event('toggle'))
  return fetch
}

describe('product release notes', () => {
  it('loads matching notes with the session and renders HTML as text', async () => {
    const fetch = openNotes('v1.0.1', Response.json({
      version: 'v1.0.1',
      notes: '### Changed\n\n- See release notes.\n- <img src=x onerror=alert(1)>',
    }))
    expect(await screen.findByRole('heading', { name: 'Changed' })).toBeDefined()
    expect(screen.getByText('See release notes.')).toBeDefined()
    expect(screen.getByText('<img src=x onerror=alert(1)>')).toBeDefined()
    expect(screen.queryByRole('img')).toBeNull()
    expect(fetch).toHaveBeenCalledWith(expect.stringMatching(/\/app\/release-notes$/), expect.objectContaining({
      credentials: 'include',
      cache: 'no-store',
    }))
  })

  it.each([
    ['different version', () => Response.json({ version: 'v1.0.2', notes: 'Notes for another deployment' })],
    ['missing notes', () => new Response(null, { status: 404 })],
  ] as const)('does not display %s', async (_name, response) => {
    openNotes('v1.0.1', response())
    expect(await screen.findByText('Release notes are temporarily unavailable.')).toBeDefined()
    expect(screen.queryByText('Notes for another deployment')).toBeNull()
  })
})

// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ProductReleaseNotes } from './ProductReleaseNotes'

const dialogPrototype = HTMLDialogElement.prototype
const originalShowModal = Object.getOwnPropertyDescriptor(dialogPrototype, 'showModal')
const originalClose = Object.getOwnPropertyDescriptor(dialogPrototype, 'close')

beforeEach(() => {
  Object.defineProperty(dialogPrototype, 'showModal', {
    configurable: true, value(this: HTMLDialogElement) { this.open = true },
  })
  Object.defineProperty(dialogPrototype, 'close', {
    configurable: true, value(this: HTMLDialogElement) { this.open = false },
  })
})

afterEach(() => {
  cleanup()
  Reflect.deleteProperty(dialogPrototype, 'showModal')
  Reflect.deleteProperty(dialogPrototype, 'close')
  if (originalShowModal) Object.defineProperty(dialogPrototype, 'showModal', originalShowModal)
  if (originalClose) Object.defineProperty(dialogPrototype, 'close', originalClose)
  vi.unstubAllGlobals()
})

function openNotes(version: string, response: Response) {
  const fetch = vi.fn().mockResolvedValue(response)
  vi.stubGlobal('fetch', fetch)
  render(<ProductReleaseNotes version={version} />)
  expect(fetch).not.toHaveBeenCalled()
  fireEvent.click(screen.getByRole('button', { name: 'What’s new' }))
  return fetch
}

describe('product release notes', () => {
  it('opens a local preview without fetching and returns focus when dismissed', () => {
    const fetch = vi.fn()
    vi.stubGlobal('fetch', fetch)
    render(<ProductReleaseNotes version={null} />)
    const trigger = screen.getByRole('button', { name: 'What’s new' })
    expect(screen.queryByRole('dialog')).toBeNull()
    fireEvent.click(trigger)
    const dialog = screen.getByRole('dialog', { name: 'What’s new' })
    expect(screen.getByRole('heading', { name: 'Release notes preview' })).toBeDefined()
    expect(fetch).not.toHaveBeenCalled()
    fireEvent(dialog, new Event('cancel', { cancelable: true }))
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(document.activeElement).toBe(trigger)
  })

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

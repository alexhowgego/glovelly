// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import StagingToolsModal from './StagingToolsModal'

const serverTime = '2026-12-31T12:00:00Z'
const expiresAt = '2026-12-31T14:00:00Z'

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
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

it('uses the shared API expiry and keeps the workspace URL', async () => {
  const fetch = vi.fn()
    .mockResolvedValueOnce(Response.json({ expiresAt: null, serverTime }))
    .mockResolvedValueOnce(Response.json({ expiresAt, serverTime }))
    .mockResolvedValueOnce(Response.json({ expiresAt, serverTime }))
  vi.stubGlobal('fetch', fetch)
  const originalUrl = window.location.href
  const mount = () => render(<StagingToolsModal simulated={false} onClose={vi.fn()} onSessionExpired={vi.fn()} />)
  const first = mount()
  await screen.findByText('Idle')
  fireEvent.click(screen.getByRole('button', { name: 'Start test session' }))
  await screen.findByText('14:00 GMT')
  expect(fetch.mock.calls[1][1].method).toBe('POST')
  first.unmount()

  mount()
  await screen.findByText('14:00 GMT')
  expect(fetch.mock.calls[2][1].method).toBe('GET')
  expect(window.location.href).toBe(originalUrl)
})

it('reports unavailable state without claiming that jobs are active or paused', async () => {
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(
    Response.json({ detail: 'Staging test session status is temporarily unavailable.' }, { status: 503 }),
  ))
  render(<StagingToolsModal simulated={false} onClose={vi.fn()} onSessionExpired={vi.fn()} />)

  await screen.findByText('Staging test session status is temporarily unavailable.')
  expect(screen.queryByText('Paused')).toBeNull()
  expect(screen.getByRole('button', { name: 'Try again' })).toBeDefined()
})

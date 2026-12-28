import { expect, mock, test } from 'claude-code/testing'

const PATH = 'C:\\Local\\MyUsage\\limits.json'

const measure = (rateLimits: { kind: string; percentUsed: number; resetsAt?: string }[]) =>
  ({ context: { window: 200000 }, rateLimits, changed: ['rateLimits'] }) as never

function disk(on: any, start: Record<string, string> = {}, env: Record<string, string> = {}) {
  const files: Record<string, string> = { ...start }
  on('fs.exists', (_: unknown, e: any) => ({ value: e.path in files }))
  on('fs.read', (_: unknown, e: any) => ({ value: files[e.path] }))
  on('fs.write', (_: unknown, e: any) => { files[e.path] = e.text; return { value: undefined } })
  on('fs.rename', (_: unknown, e: any) => {
    files[e.to] = files[e.from]!
    delete files[e.from]
    return { value: undefined }
  })
  on('session.measure', (_: unknown, e: any) => ({ changed: e.changed }))
  mock.env(on, { LOCALAPPDATA: 'C:\\Local', ...env })
  return files
}

test('writes both windows with resets_at in Unix seconds, and no temp file left', async ($, on) => {
  const files = disk(on)
  await $.session.measure(measure([
    { kind: 'five_hour', percentUsed: 42, resetsAt: '2026-12-28T22:00:00.000Z' },
    { kind: 'seven_day', percentUsed: 18.5, resetsAt: '2027-01-03T10:00:00Z' },
    { kind: 'spend_limit', percentUsed: 3 },
  ]))
  expect(Object.keys(files)).toEqual([PATH])
  expect(JSON.parse(files[PATH]!)).toEqual({
    five_hour: { used_percentage: 42, resets_at: Date.UTC(2026, 11, 28, 22) / 1000 },
    seven_day: { used_percentage: 18.5, resets_at: Date.UTC(2027, 0, 3, 10) / 1000 },
  })
})

test('keeps the saved window that this measurement lacks', async ($, on) => {
  const week = { used_percentage: 18, resets_at: 1799000000 }
  const files = disk(on, { [PATH]: JSON.stringify({ seven_day: week }) })
  await $.session.measure(measure([{ kind: 'five_hour', percentUsed: 7, resetsAt: '2026-12-28T22:00:00Z' }]))
  expect(JSON.parse(files[PATH]!).seven_day).toEqual(week)
  expect(JSON.parse(files[PATH]!).five_hour.used_percentage).toBe(7)
})

test('replaces a damaged file', async ($, on) => {
  const files = disk(on, { [PATH]: '{"five_ho' })
  await $.session.measure(measure([{ kind: 'five_hour', percentUsed: 7 }]))
  expect(JSON.parse(files[PATH]!)).toEqual({ five_hour: { used_percentage: 7, resets_at: 0 } })
})

test('follows MYUSAGE_DATA like the app', async ($, on) => {
  const files = disk(on, {}, { MYUSAGE_DATA: 'D:\\data' })
  await $.session.measure(measure([{ kind: 'five_hour', percentUsed: 7 }]))
  expect(Object.keys(files)).toEqual(['D:\\data\\limits.json'])
})

test('writes nothing before the first reading', async ($, on) => {
  const files = disk(on)
  await $.session.measure(measure([]))
  expect(Object.keys(files)).toEqual([])
})

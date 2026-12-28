import type { Register, SessionRateLimit } from 'claude-code'

// Same shape as Limits in the MyUsage app's src\Core.cs.
type SavedLimit = { used_percentage: number; resets_at: number }
type Saved = { five_hour?: SavedLimit; seven_day?: SavedLimit }

const WINDOWS = ['five_hour', 'seven_day'] as const

function toSaved(limit: SessionRateLimit): SavedLimit {
  const ms = Date.parse(limit.resetsAt ?? '')
  return {
    used_percentage: limit.percentUsed,
    resets_at: Number.isNaN(ms) ? 0 : Math.floor(ms / 1000), // the app reads 0 as "unknown"
  }
}

function parse(text: string): Saved {
  try {
    const root: unknown = JSON.parse(text)
    return typeof root === 'object' && root !== null ? (root as Saved) : {}
  } catch {
    return {}
  }
}

export const register: Register = on => {
  // Own temp name per loaded copy, so two sessions never write the same one.
  const suffix = `.${crypto.randomUUID()}.tmp`

  on('session.measure', async ($, e, next) => {
    const result = await next(e)

    const fresh: Saved = {}
    for (const kind of WINDOWS) {
      const limit = e.rateLimits.find(l => l.kind === kind)
      if (limit) fresh[kind] = toSaved(limit)
    }
    if (!fresh.five_hour && !fresh.seven_day) return result

    // Same folder as Paths.DataDir in the app.
    const local = await $.env.get('LOCALAPPDATA')
    const dir = (await $.env.get('MYUSAGE_DATA')) || (local && `${local}\\MyUsage`)
    if (!dir) return result
    const path = `${dir}\\limits.json`

    // A window missing from this measurement keeps its last saved value.
    const old = (await $.fs.exists(path)) ? parse(await $.fs.read(path)) : {}
    const out: Saved = {}
    for (const kind of WINDOWS) {
      const limit = fresh[kind] ?? old[kind]
      if (limit) out[kind] = limit
    }

    // Rename in one step, so the app never reads a half-written file.
    await $.fs.write(path + suffix, JSON.stringify(out))
    await $.fs.rename(path + suffix, path)
    return result
  })
}

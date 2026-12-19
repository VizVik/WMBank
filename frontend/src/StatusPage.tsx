import { useEffect, useState } from 'react'

type Status = 'Checking' | 'Connected' | 'Unavailable' | 'Unknown'

async function probe(path: string, signal: AbortSignal): Promise<Status> {
  try {
    const response = await fetch('/api/health/' + path, { signal, cache: 'no-store' })
    const body = await response.text()
    if (response.ok && body === 'Healthy') return 'Connected'
    if (response.status === 503 && body === 'Unhealthy') return 'Unavailable'
  } catch {
    // An unreachable server cannot report its database state.
  }
  return 'Unknown'
}

export default function StatusPage() {
  const [attempt, setAttempt] = useState(0)
  const [status, setStatus] = useState<Status[]>(['Checking', 'Checking'])
  useEffect(() => {
    const controller = new AbortController()
    const signal = AbortSignal.any([controller.signal, AbortSignal.timeout(6000)])
    Promise.all([probe('live', signal), probe('ready', signal)]).then(([api, db]) => {
      if (!controller.signal.aborted) setStatus([api === 'Unknown' ? 'Unavailable' : api, db])
    })
    return () => controller.abort()
  }, [attempt])

  return (
    <>
      <header className="border-b-2 border-gold bg-navy px-6 py-6 text-center font-serif text-3xl text-white">
        <span className="text-gold">WM</span>Bank
      </header>
      <main className="mx-auto mt-16 max-w-lg px-5 sm:mt-28">
        <h1 className="font-serif text-4xl">Service status</h1>
        <dl aria-live="polite" className="my-7 divide-y divide-slate-200 rounded-xl border border-slate-200 bg-white px-5 shadow-sm">
          {['Backend API', 'PostgreSQL'].map((label, i) => (
            <div key={label} className="flex justify-between gap-2 py-5">
              <dt>{label}</dt>
              <dd className={status[i] === 'Connected' ? 'text-emerald-800' : 'text-amber-900'}>
                {status[i]}
              </dd>
            </div>
          ))}
        </dl>
        <button className="cursor-pointer rounded-md bg-navy px-5 py-3 text-white hover:bg-slate-700 focus-visible:outline-2 focus-visible:outline-offset-4 disabled:opacity-60"
          disabled={status[0] === 'Checking'}
          onClick={() => {
            setStatus(['Checking', 'Checking'])
            setAttempt(value => value + 1)
          }}>
          {status[0] === 'Checking' ? 'Checking…' : 'Check again'}
        </button>
      </main>
    </>
  )
}

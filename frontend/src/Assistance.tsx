import { useState } from 'react'
import { api } from './api'
import { date, useAction } from './banking'
import type { Thread } from './Support'

type Analysis = {
  id: string; sentimentProvider: string; generativeProvider: string; modelIdentifier: string
  generatedAtUtc: string; outcome: string; applicationVersion: string | null; ticketVersion: string
  sentiment: { label: string; positive: number | null; negative: number | null; neutral: number | null; mixed: number | null } | null
  generation: {
    summary: string; suggestedResponse: string; policyReferences: string[]
    nextBestActions: { priority: number; action: string; reason: string }[]
  } | null
}

export function Assistance({ thread, url, insert }: {
  thread: Thread; url: string; insert: (draft: string, analysis: string) => void
}) {
  const [result, setResult] = useState<Analysis>()
  const [stale, setStale] = useState(false)
  const action = useAction()
  const generation = result?.generation
  const tone = result?.sentiment
  async function current(analysis: Analysis) {
    const latest = await api<Thread>(url)
    const changed = latest.version !== analysis.ticketVersion ||
      (latest.application?.version ?? null) !== analysis.applicationVersion
    setStale(changed)
    return !changed
  }
  return <aside className="box ai">
    <h3>Agent assistance</h3>
    <p>Review suggestions before sending. Refresh if the conversation changes.</p>
    <button className="primary" disabled={action.busy} onClick={() => action.run(async () => {
      const response = await api<Analysis>(url + '/analyze', 'POST', { version: thread.version })
      await current(response)
      setResult(response)
    })}>{action.busy ? 'Checking…' : result ? 'Regenerate assistance' : 'Generate assistance'}</button>
    {action.error && <p role="alert">{action.error}</p>}
    {result && <>
      <small>{result.generativeProvider} · {result.modelIdentifier || 'No model configured'} · {date(result.generatedAtUtc)}</small>
      {stale && <p role="alert">Context changed. Refresh the ticket and generate again.</p>}
      {result.outcome !== 'Complete' && <p role="status">{result.generativeProvider} assistance is incomplete. Retry later or reply manually.</p>}
      <h4>Customer sentiment</h4>
      <p>{tone?.label ?? 'Unavailable'} · {result.sentimentProvider}</p>
      <small>Latest customer message</small>
      {tone && tone.positive === null && <small>This provider returns a label only.</small>}
      {tone && (['positive', 'negative', 'neutral', 'mixed'] as const).map(key => {
        const score = tone[key]
        return score === null ? null : <label key={key} className="score">{key}
          <meter min="0" max="1" value={score} />{score.toFixed(3)}
        </label>
      })}
      {generation ? <>
        <h4>Ticket summary</h4><p>{generation.summary}</p>
        <h4>Suggested response</h4><p>{generation.suggestedResponse}</p>
        <button disabled={stale || action.busy} onClick={() => action.run(async () => {
          if (await current(result)) insert(generation.suggestedResponse, result.id)
        })}>Insert suggestion</button>
        <h4>Next-best actions</h4>
        <ol className="list-decimal pl-5">{generation.nextBestActions.map(item => <li key={item.priority}>
          <b>{item.action.replace(/^\s*\d+[.)]\s+/, '')}</b><p>{item.reason}</p>
        </li>)}</ol>
        <small>Policies · {generation.policyReferences.join(', ')}</small>
      </> : <p>Summary, draft and actions unavailable.</p>}
      <button onClick={() => setResult(undefined)}>Discard suggestion</button>
    </>}
  </aside>
}

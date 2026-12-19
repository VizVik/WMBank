import { useState } from 'react'
import { Link, Route, Routes, useLocation, useNavigate, useParams } from 'react-router-dom'
import { api } from './api'
import { date, label, useAction, useResource, type Summary } from './banking'
import { Assistance } from './Assistance'

const categories = ['ApplicationStatus', 'KycDocuments', 'ProfileAndAccount', 'ProductInformation', 'TechnicalIssue', 'Other']
const statuses = ['Open', 'InProgress', 'AwaitingCustomer', 'Resolved']
const priorities = ['Low', 'Normal', 'High', 'Urgent']
type Row = {
  id: string; reference: string; subject: string; category: string; status: string
  priority: string; updatedAtUtc: string; assigned: boolean
}
export type Thread = {
  ticket: Row; version: string
  application: { product: string; status: string; version: string; proofs: { type: string; status: string }[] } | null
  messages: { sender: string; body: string; createdAtUtc: string; aiAssisted: boolean }[]
}

function options(items: string[]) {
  return items.map(item => <option value={item} key={item}>{label(item)}</option>)
}

export function Support({ agent }: { agent: boolean }) {
  const location = useLocation()
  const base = agent ? '/support' : '/customer/support'
  const path = agent ? '/support/tickets' : '/tickets'
  const [filters, setFilters] = useState<Record<string, string>>({})
  function filter(key: string, value: string) {
    const next = { ...filters }
    if (value) next[key] = value
    else delete next[key]
    setFilters(next)
  }
  const content = <>
    <div className="row">
      <h2>{agent ? 'WM Assist' : 'Customer support'}</h2>
      {!agent && <Link to={base + '/new'} className="primary">New ticket</Link>}
    </div>
    <div className={agent ? 'support-grid' : 'support-grid personal'}>
      <aside className="box">
        <h3>{agent ? 'Shared queue' : 'My tickets'}</h3>
        {agent && <div className="filters">
          <label className="field">Search tickets<input type="search" placeholder="Reference or subject"
            value={filters.search ?? ''} onChange={e => filter('search', e.target.value)} /></label>
          {Object.entries({ status: statuses, priority: priorities, category: categories }).map(([key, values]) =>
            <label key={key} className="field capitalize">{key}
              <select value={filters[key] ?? ''} onChange={e => filter(key, e.target.value)}>
                <option value="">All</option>{options(values)}
              </select>
            </label>)}
        </div>}
        <Queue key={location.key} base={base} path={path + '?' + new URLSearchParams(filters)} />
      </aside>
      <Routes key={location.key}>
        <Route index element={<section className="box"><h3>Conversation</h3><p>Select a ticket to see its messages.</p></section>} />
        {!agent && <Route path="new" element={<NewTicket />} />}
        <Route path=":id" element={<Conversation agent={agent} path={path} />} />
      </Routes>
    </div>
  </>
  return agent ? <main className="bank console">{content}</main> : content
}

function Queue({ base, path }: { base: string; path: string }) {
  const { data, error } = useResource<Row[]>(path)
  if (!data) return <p role="status">{error || 'Loading tickets…'}</p>
  if (!data.length) return <p>No matching tickets.</p>
  return <div className="queue">{data.map(t =>
    <Link className="case" key={t.id} to={base + '/' + t.id}>
      <small>{t.reference}</small>
      <p className="my-2 font-semibold">{t.subject}</p>
      <div className="flex flex-wrap gap-1"><span className="badge">{label(t.status)}</span>
        <span className="badge">{t.priority}</span></div>
      <small>{label(t.category)} · {t.assigned ? (base === '/support' ? 'Assigned to you' : 'Assigned') : 'Unassigned'}</small>
    </Link>)}</div>
}

function NewTicket() {
  const applications = useResource<Summary[]>('/applications')
  const action = useAction()
  const navigate = useNavigate()
  return <section className="box">
    <h3>New support ticket</h3>
    <form onSubmit={event => {
      event.preventDefault()
      const values = Object.fromEntries(new FormData(event.currentTarget))
      void action.run(async () => {
        const ticket = await api<{ id: string }>('/tickets', 'POST', { ...values, applicationId: values.applicationId || null })
        navigate('/customer/support/' + ticket.id)
      })
    }}>
      <label className="field">Subject<input name="subject" required minLength={3} maxLength={140} /></label>
      <label className="field">Category<select name="category" required>
        <option value="">Select category</option>{options(categories)}
      </select></label>
      <label className="field">Linked application (optional)<select name="applicationId" disabled={!applications.data}>
        <option value="">No linked application</option>
        {applications.data?.map(a => <option key={a.id} value={a.id}>{a.reference} · {a.product}</option>)}
      </select></label>
      {!applications.data && !applications.error && <small>Loading your applications…</small>}
      {applications.error && <p role="alert">{applications.error}</p>}
      <label className="field">Message<textarea name="body" required rows={5} maxLength={2000} /></label>
      <small>Keep passwords, account numbers and identification details out of messages.</small>
      {action.error && <p role="alert">{action.error}</p>}
      <button disabled={action.busy} className="primary">{action.busy ? 'Creating…' : 'Create ticket'}</button>
    </form>
  </section>
}

function Conversation({ agent, path }: { agent: boolean; path: string }) {
  const { id } = useParams()
  const url = path + '/' + id
  const { data, error } = useResource<Thread>(url)
  const [body, setBody] = useState('')
  const [analysisId, setAnalysis] = useState<string | null>(null)
  const action = useAction()
  const navigate = useNavigate()
  const location = useLocation()
  const reload = () => navigate(location.pathname, { replace: true })
  if (!data) return <p role="status">{error || 'Loading conversation…'}</p>
  const { ticket, application, version } = data
  const resolved = ticket.status === 'Resolved'
  const canReply = !resolved && (!agent || ticket.assigned)

  function update(operation: string, values = {}) {
    void action.run(async () => {
      await api(url + '/' + operation, 'POST', { version, ...values })
      reload()
    })
  }

  return <>
    <section className="box">
      <small>{ticket.reference} · {label(ticket.category)}</small>
      <h3>{ticket.subject}</h3>
      <div className="row">
        <span className="badge">{label(ticket.status)} · {ticket.priority}</span>
        <button disabled={action.busy} onClick={() => { if (!body || confirm('Discard draft and refresh?')) reload() }}>Refresh</button>
      </div>
      {application && <section className="context">
        <b>{application.product} · {label(application.status)}</b>
        {application.proofs.map(proof => <p key={proof.type}>{label(proof.type)} — {proof.status}</p>)}
      </section>}
      {data.messages.map((m, i) => <article key={i} className={'bubble ' + m.sender}>
        <small>{m.sender} · {date(m.createdAtUtc)}{m.aiAssisted && ' · AI-assisted'}</small>
        <p className="whitespace-pre-wrap">{m.body}</p>
      </article>)}
      {action.error && <p role="alert">{action.error}</p>}
      <fieldset className="grid min-w-0 gap-4" disabled={action.busy}>
        {agent && !ticket.assigned && <button className="primary" onClick={() => update('assign')}>Claim ticket</button>}
        {!agent && resolved && <button onClick={() => update('reopen')}>Reopen ticket</button>}
        {agent && canReply && <div className="row">
          <label className="field">Ticket priority<select disabled={!!body} value={ticket.priority}
            onChange={e => update('priority', { priority: e.target.value })}>{options(priorities)}</select></label>
          <label className="field">Ticket status<select disabled={!!body} value={ticket.status}
            onChange={e => update('status', { status: e.target.value })}>{options(statuses.slice(1, 3))}</select></label>
        </div>}
        {canReply && <form onSubmit={event => { event.preventDefault(); update('messages', { body, analysisId }) }}>
          <label className="field">Reply<textarea aria-label="Reply" rows={5} required maxLength={2000} value={body} onChange={e => {
            setBody(e.target.value)
            if (!e.target.value) setAnalysis(null)
          }} /></label>
          {analysisId && <small>AI-assisted draft. Check facts and wording before sending.</small>}
          <div className="row">
            <button className="primary" disabled={!body.trim()}>{action.busy ? 'Saving…' : 'Send reply'}</button>
            {analysisId && <button type="button" onClick={() => { setBody(''); setAnalysis(null) }}>Discard draft</button>}
            {agent && <button type="button" disabled={!!body} onClick={() => {
              if (confirm('Resolve this ticket?')) update('status', { status: 'Resolved' })
            }}>Resolve ticket</button>}
          </div>
        </form>}
      </fieldset>
    </section>
    {agent && canReply && <Assistance thread={data} url={url} insert={(draft, analysis) => {
      if (!body || confirm('Replace the current draft?')) { setBody(draft); setAnalysis(analysis) }
    }} />}
  </>
}

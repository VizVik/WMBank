import { useState } from 'react'
import { Link, NavLink, Navigate, Route, Routes, useLocation, useNavigate } from 'react-router-dom'
import { api } from './api'
import { date, label, statuses, useAction, useResource, type Notice, type Product, type Summary } from './banking'
import { ApplicationPage } from './ApplicationPage'

export function BankingPortal({ officer }: { officer: boolean }) {
  const home = officer ? '/officer' : '/customer'
  const location = useLocation()
  const navigate = useNavigate()
  const refresh = () => navigate(location.pathname, { replace: true })
  return <main className="bank">
    <div className="mast">
      <div>
        <p className="eyebrow">Assessment demo · Fictional data only</p>
        <h1>{officer ? 'WM Operations' : 'WM Personal'}</h1>
      </div>
      <nav aria-label="Workspace">
        <NavLink end to={home}>{officer ? 'Review queue' : 'Overview'}</NavLink>
        {!officer && <>
          <NavLink to="/customer/products">Products</NavLink>
          <NavLink to="/customer/inbox">Inbox <Unread key={location.key} /></NavLink>
          <NavLink to="/customer/profile">Edit profile</NavLink>
        </>}
      </nav>
    </div>
    <Routes key={location.key}>
      <Route index element={<Overview officer={officer} />} />
      {!officer && <Route path="products" element={<Catalog />} />}
      {!officer && <Route path="inbox" element={<Inbox refresh={refresh} />} />}
      <Route path="applications/:id" element={<ApplicationPage officer={officer} refresh={refresh} />} />
      <Route path="*" element={<Navigate to={home} replace />} />
    </Routes>
  </main>
}

function Unread() {
  const { data } = useResource<number>('/notifications/unread-count')
  return data === undefined ? null : <span className="badge">{data} unread</span>
}

function Overview({ officer }: { officer: boolean }) {
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('')
  const query = new URLSearchParams({ search })
  if (status) query.set('status', status)
  const path = officer ? '/officer/applications?' + query : '/applications'
  const { data, error } = useResource<Summary[]>(path)
  return <>
    {officer ? <div className="box flex flex-wrap gap-4">
      <label className="field grow">Search reference<input type="search" value={search} onChange={e => setSearch(e.target.value)} /></label>
      <label className="field">Status<select value={status} onChange={e => setStatus(e.target.value)}>
        <option value="">All submitted cases</option>
        {statuses.slice(1).map(s => <option key={s} value={s}>{label(s)}</option>)}
      </select></label>
    </div> : data && <div className="tiles">
      <section className="box">Applications<strong>{data.length}</strong></section>
      <section className="box">Awaiting your action<strong>{data.filter(a => ['Draft', 'NeedsCorrection'].includes(a.status)).length}</strong></section>
      <section className="box">Approved<strong>{data.filter(a => a.status === 'Approved').length}</strong></section>
    </div>}
    <section className="box">
      <div className="row">
        <h2>{officer ? 'Shared review queue' : 'Your applications'}</h2>
        {!officer && <Link className="primary" to="/customer/products">Browse products</Link>}
      </div>
      {!data && <p role="status">{error || 'Loading applications…'}</p>}
      {data?.length === 0 && <p>{officer ? 'No matching applications.' : 'Choose a product to start your first draft.'}</p>}
      {data?.map(a => <Link className="case row" key={a.id} to={'applications/' + a.id}>
        <div><b>{a.product}</b><p>{a.reference}</p></div>
        <small>Updated {date(a.updatedAtUtc)}</small>
        <span className={'badge ' + a.status}>{label(a.status)}</span>
      </Link>)}
    </section>
  </>
}

function Catalog() {
  const { data, error } = useResource<Product[]>('/products')
  const action = useAction()
  const navigate = useNavigate()
  if (!data) return <p role="status">{error || 'Loading products…'}</p>
  return <>
    <h2>Choose a product</h2>
    <p>These are assessment examples. No accounts are opened or funds issued.</p>
    {action.error && <p role="alert">{action.error}</p>}
    {!data.length && <p>No products are currently available.</p>}
    <div className="tiles">
      {data.map(product => <section className="box grid gap-4" key={product.id}>
        <h3>{product.name}</h3>
        <p>{product.description}</p>
        <small>Synthetic files required — {product.requiredDocuments.map(label).join(', ')}</small>
        <button className="primary self-end" disabled={action.busy} onClick={() => action.run(async () => {
          const draft = await api('/applications', 'POST', { productId: product.id })
          navigate('/customer/applications/' + draft.id)
        })}>Start {product.name} draft</button>
      </section>)}
    </div>
  </>
}

function Inbox({ refresh }: { refresh: () => void }) {
  const { data, error } = useResource<Notice[]>('/notifications')
  const action = useAction()
  if (!data) return <p role="status">{error || 'Loading inbox…'}</p>
  function mark(path: string) {
    void action.run(async () => {
      await api('/notifications/' + path, 'POST')
      refresh()
    })
  }
  return <section className="box">
    <div className="row">
      <h2>Notifications</h2>
      {data.some(n => !n.readAtUtc) && <button disabled={action.busy} onClick={() => mark('read-all')}>Mark all as read</button>}
    </div>
    {action.error && <p role="alert">{action.error}</p>}
    {!data.length && <p>No notifications yet.</p>}
    {data.map(n => <article className="case" key={n.id}>
      <div className="row"><h3>{n.title}</h3><small>{date(n.createdAtUtc)}</small></div>
      <p className="my-3">{n.message}</p>
      <div className="row">
        <Link to={'/customer/applications/' + n.relatedApplicationId}>View application</Link>
        {!n.readAtUtc && <button disabled={action.busy} onClick={() => mark(n.id + '/read')}>Mark as read</button>}
      </div>
    </article>)}
  </section>
}

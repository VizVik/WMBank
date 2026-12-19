import { useEffect, useState } from 'react'
import { BrowserRouter, Link, Navigate, Route, Routes } from 'react-router-dom'
import { api, ApiError, explain, type Session } from './api'
import { AuthForm, ProfileForm } from './Forms'
import StatusPage from './StatusPage'
import { BankingPortal } from './BankingPortal'

const portals = {
  Customer: { path: '/customer', title: 'WM Personal', label: 'Customer' },
  BankingOfficer: { path: '/officer', title: 'WM Operations', label: 'Banking officer' },
  SupportAgent: { path: '/support', title: 'WM Assist', label: 'Support agent' },
}

function Workspace() {
  const [session, setSession] = useState<Session | null>()
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  async function restore() {
    try {
      setSession(await api<Session>('/auth/me'))
      setError('')
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) setSession(null)
      else setError(explain(err))
    }
  }
  useEffect(() => {
    let active = true
    api<Session>('/auth/me').then(user => {
      if (active) setSession(user)
    }).catch(err => {
      if (!active) return
      if (err instanceof ApiError && err.status === 401) setSession(null)
      else setError(explain(err))
    })
    return () => { active = false }
  }, [])

  async function logout() {
    setBusy(true)
    try {
      await api('/auth/logout', 'POST')
      setSession(null)
      setError('')
    } catch (err) {
      setError(explain(err))
    } finally {
      setBusy(false)
    }
  }

  const portal = session && portals[session.role]
  const home = portal ? portal.path : '/login'
  const redirect = <Navigate to={home} replace />
  return <>
    <header className="flex items-center justify-between bg-navy px-[6vw] py-5 text-white">
      <Link className="font-serif text-3xl no-underline!" to={home}><span className="text-gold">WM</span>Bank</Link>
      {session && <button className="cursor-pointer underline underline-offset-4" disabled={busy} onClick={logout}>
        {busy ? 'Signing out…' : 'Sign out'}
      </button>}
    </header>
    {error && <p className="mx-auto max-w-xl" role="alert">{error} <button onClick={restore}>Retry session check</button></p>}
    {session === undefined ? <p className="p-8 text-center" role="status">{!error && 'Checking session…'}</p> :
      <Routes>
        <Route path="/login" element={session ? redirect : <AuthForm key="login" register={false} restore={restore} />} />
        <Route path="/register" element={session ? redirect : <AuthForm key="register" register restore={restore} />} />
        <Route path="/customer/profile" element={session?.role === 'Customer' ? <ProfileForm /> : redirect} />
        {session?.role === 'Customer' && <Route path="/customer/*" element={<BankingPortal officer={false} />} />}
        {session?.role === 'BankingOfficer' && <Route path="/officer/*" element={<BankingPortal officer />} />}
        {portal && session?.role === 'SupportAgent' && <Route path={portal.path} element={
          <main className="panel">
            <p className="eyebrow">{portal.label}</p>
            <h1>{portal.title}</h1>
            <p className="mb-6 break-all">Signed in as {session.email}</p>
          </main>
        } />}
        <Route path="*" element={redirect} />
      </Routes>}
    <footer className="py-6 text-center text-sm"><Link to="/status">Service status</Link></footer>
  </>
}

export default function App() {
  return <BrowserRouter>
    <Routes>
      <Route path="/status" element={<StatusPage />} />
      <Route path="*" element={<Workspace />} />
    </Routes>
  </BrowserRouter>
}

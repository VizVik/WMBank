import { useEffect, useState, type SubmitEvent, type InputHTMLAttributes } from 'react'
import { Link, useNavigate, useLocation } from 'react-router-dom'
import { api, explain } from './api'

function Field({ label, ...props }: InputHTMLAttributes<HTMLInputElement> & { label: string }) {
  return <label className="field">{label}<input {...props} /></label>
}

function Submit({ busy, label }: { busy: boolean; label: string }) {
  return <button className="primary" disabled={busy}>{busy ? 'Please wait…' : label}</button>
}

export function AuthForm({ register, restore }: { register: boolean; restore: () => Promise<void> }) {
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const navigate = useNavigate()
  const location = useLocation()
  const title = register ? 'Create your profile' : 'Welcome back'

  async function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    const data = Object.fromEntries(new FormData(event.currentTarget))
    setBusy(true)
    setError('')
    try {
      if (register) {
        await api('/auth/register', 'POST', data)
        navigate('/login', { replace: true, state: { registered: true } })
      } else {
        await api('/auth/login', 'POST', data)
        await restore()
      }
    } catch (err) {
      setError(explain(err))
    } finally {
      setBusy(false)
    }
  }

  return <main className="entry">
    <aside>
      <div className="seal" aria-hidden="true">WM</div>
      <p className="eyebrow">WMBank</p>
      <h1>{register ? 'WM Personal' : 'Account access'}</h1>
      <p>{register ? 'Register as a customer to manage your personal details.' :
        'Sign in to your customer or staff workspace.'}</p>
    </aside>
    <form onSubmit={submit}>
      <h2>{title}</h2>
      {!register && location.state?.registered && <p role="status">Profile created. Sign in to continue.</p>}
      {register && <small>Use synthetic details only. Do not enter real personal information.</small>}
      {register && <Field name="fullName" label="Full name" autoComplete="name" maxLength={100} required />}
      <Field name="email" label="Email address" type="email" autoComplete="username" maxLength={254} required />
      <Field name="password" label="Password" type="password" maxLength={128} required
        minLength={register ? 12 : 1} autoComplete={register ? 'new-password' : 'current-password'} />
      {register && <small>Use 12–128 characters including uppercase, lowercase, a number and a symbol.</small>}
      {error && <p role="alert">{error}</p>}
      <Submit busy={busy} label={register ? 'Create account' : 'Sign in'} />
      <Link to={register ? '/login' : '/register'}>{register ? 'Back to sign in' : 'Create a customer account'}</Link>
    </form>
  </main>
}

type Profile = {
  email: string; fullName: string; phoneNumber: string | null
  address: string | null; city: string | null; postalCode: string | null
}

export function ProfileForm() {
  const [profile, setProfile] = useState<Profile>()
  const [error, setError] = useState('')
  const [saved, setSaved] = useState(false)
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    api<Profile>('/profile').then(setProfile).catch(err => setError(explain(err)))
  }, [])

  async function save(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    const fields = new FormData(event.currentTarget)
    const changes = Object.fromEntries(Array.from(fields, ([key, value]) => [key, String(value).trim() || null]))
    setBusy(true)
    setSaved(false)
    setError('')
    try {
      await api('/profile', 'PUT', changes)
      setSaved(true)
    } catch (err) {
      setError(explain(err))
    } finally {
      setBusy(false)
    }
  }

  if (!profile) return <main className="panel">{error || 'Loading profile…'}</main>
  return <main className="panel">
    <Link to="/customer">← WM Personal</Link>
    <h1>Personal details</h1>
    <p className="break-all">{profile.email}</p>
    <form onSubmit={save} onChange={() => setSaved(false)}>
      <Field name="fullName" label="Full name (required)" defaultValue={profile.fullName} maxLength={100} autoComplete="name" required />
      <Field name="phoneNumber" label="Phone number" type="tel" defaultValue={profile.phoneNumber ?? ''} maxLength={24} autoComplete="tel" />
      <Field name="address" label="Street address" defaultValue={profile.address ?? ''} maxLength={200} autoComplete="street-address" />
      <div className="grid gap-4 sm:grid-cols-2">
        <Field name="city" label="City" defaultValue={profile.city ?? ''} maxLength={80} autoComplete="address-level2" />
        <Field name="postalCode" label="Postal code" defaultValue={profile.postalCode ?? ''} maxLength={16} autoComplete="postal-code" />
      </div>
      {error && <p role="alert">{error}</p>}
      {saved && <p role="status">Changes saved.</p>}
      <Submit busy={busy} label="Save changes" />
    </form>
  </main>
}

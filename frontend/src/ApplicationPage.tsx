import { useState, type SubmitEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api } from './api'
import { date, label, useAction, useResource, type Detail, type Fields } from './banking'

type Operation = (path: string, reason?: string) => void

export function ApplicationPage({ officer, refresh }: { officer: boolean; refresh: () => void }) {
  const { id } = useParams()
  const path = (officer ? '/officer' : '') + '/applications/' + id
  const { data, error } = useResource<Detail>(path)
  const action = useAction()
  const [dirty, setDirty] = useState(false)
  if (!data) return <p role="status">{error || 'Loading application…'}</p>
  const { version, status, customer } = data
  const editable = !officer && (status === 'Draft' || status === 'NeedsCorrection')
  const review = officer && status === 'UnderReview'
  const ready = data.product.requiredDocuments.every(type =>
    data.documents.some(d => d.documentType === type && d.verificationStatus === 'Verified'))

  function change(url: string, body: unknown, method: 'POST' | 'PUT' = 'POST') {
    void action.run(async () => {
      await api(path + url, method, body)
      refresh()
    })
  }
  const operate: Operation = (url, reason) => change(url, { version, reason })

  return <>
    <div className="row">
      <div><h2>{data.product.name}</h2><p>{data.reference}</p></div>
      <span className={'badge ' + status}>{label(status)}</span>
    </div>
    {data.decisionReason && <p className="box">{data.decisionReason}</p>}
    {action.error && <p role="alert">{action.error} <button onClick={refresh}>Refresh application</button></p>}
    {action.busy && <p role="status">Saving changes…</p>}
    <div className="detail-grid">
      <fieldset className="min-w-0" disabled={action.busy}>
        {officer && <section className="box">
          <h3>Applicant</h3><b>{customer.fullName}</b><p>{customer.email} · {customer.phoneNumber}</p>
          <p>{[customer.address, customer.city, customer.postalCode].filter(Boolean).join(', ')}</p>
        </section>}
        {editable && <p>Complete all <Link to="/customer/profile">profile fields</Link> before submission.</p>}
        <ProductFields data={data} editable={editable} dirty={() => setDirty(true)}
          save={fields => change('', { version, fields }, 'PUT')} />
        {dirty && <p role="status">Save your changes before uploading or submitting.</p>}
        {officer && status === 'Submitted' &&
          <button className="primary" onClick={() => operate('/review')}>Begin review</button>}
        <fieldset className="box" disabled={dirty}>
          <h3>Required documents</h3>
          {editable && <p>PDF, PNG or JPEG, up to 5 MB each.</p>}
          {editable && <small id="proof-guidance">Use synthetic documents only. Never upload real identification.</small>}
          {data.product.requiredDocuments.map(type => {
            const doc = data.documents.find(d => d.documentType === type)
            return <section className="case grid gap-3" key={type}>
              <div className="row"><b>{label(type)}</b>
                <span className={'badge ' + doc?.verificationStatus}>{doc?.verificationStatus ?? 'Missing'}</span>
              </div>
              {doc && <a href={`/api/applications/${id}/documents/${doc.id}`} download>Download {doc.fileName}</a>}
              {doc?.remarks && <p>{doc.remarks}</p>}
              {editable && <form onSubmit={event => {
                event.preventDefault()
                const body = new FormData(event.currentTarget)
                body.set('version', version)
                change('/documents/' + type, body)
              }}>
                <label className="field">{label(type)}
                  <input type="file" name="file" required accept=".pdf,.png,.jpg,.jpeg" aria-describedby="proof-guidance" />
                </label>
                <button>{doc ? 'Replace' : 'Upload'} {label(type)}</button>
              </form>}
              {review && doc?.verificationStatus === 'Pending' &&
                <DocumentCheck type={type} id={doc.id} operate={operate} />}
            </section>
          })}
        </fieldset>
        {editable && <button className="primary" disabled={dirty} onClick={() => operate('/submit')}>
          {status === 'Draft' ? 'Submit application' : 'Resubmit application'}
        </button>}
        {review && <Decision ready={ready} operate={operate} />}
      </fieldset>
      <section className="box self-start">
        <h3>Status timeline</h3>
        <ol className="timeline">
          {data.history.map((event, index) => <li key={index}>
            <b>{label(event.newStatus)}</b>
            <p>{event.reason}</p>
            <small>{date(event.changedAtUtc)}</small>
          </li>)}
        </ol>
      </section>
    </div>
  </>
}

function ProductFields({ data, editable, dirty, save }: {
  data: Detail; editable: boolean; dirty: () => void; save: (fields: Partial<Fields>) => void
}) {
  const type = data.product.productType
  const labels: Partial<Record<keyof Fields, string>> = type === 'Savings'
    ? { purpose: 'Account purpose', occupation: 'Occupation' }
    : type === 'Card' ? { employmentType: 'Employment type', amount: 'Requested credit limit (INR)' }
      : { amount: 'Requested amount (INR)', purpose: 'Loan purpose', tenureMonths: 'Tenure in months' }

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    const fields = new FormData(event.currentTarget)
    const values = Object.fromEntries(Array.from(fields, ([key, value]) => {
      if (!value) return [key, null]
      return [key, key === 'amount' || key === 'tenureMonths' ? Number(value) : value]
    }))
    save(values)
  }

  return <section className="box">
    <h3>Application details</h3>
    <form onSubmit={submit} onChange={dirty}>
      {(Object.keys(labels) as (keyof Fields)[]).map(key => {
        const numeric = key === 'amount' || key === 'tenureMonths'
        return editable ? <label key={key} className="field">{labels[key]}
          <input name={key} type={numeric ? 'number' : 'text'} defaultValue={data.fields[key] ?? ''}
            min={numeric ? 1 : undefined} max={key === 'amount' ? 1000000 : 60}
            step={key === 'amount' ? '0.01' : 1} maxLength={key === 'purpose' ? 180 : 80} />
        </label> : <div className="row" key={key}>{labels[key]}<b>{data.fields[key]}</b></div>
      })}
      {editable && <button>Save draft</button>}
    </form>
  </section>
}

function DocumentCheck({ id, type, operate }: { id: string; type: string; operate: Operation }) {
  const [remarks, setRemarks] = useState('')
  return <>
    <label className="field">Remarks for {label(type)}
      <input maxLength={500} value={remarks} onChange={e => setRemarks(e.target.value)} placeholder="Required for rejection" />
    </label>
    <div className="row">
      <button onClick={() => operate('/documents/' + id + '/verify', remarks)}>Verify {label(type)}</button>
      <button disabled={!remarks.trim()} onClick={() => operate('/documents/' + id + '/reject', remarks)}>Reject {label(type)}</button>
    </div>
  </>
}

function Decision({ ready, operate }: { ready: boolean; operate: Operation }) {
  const [reason, setReason] = useState('')
  function confirmAction(action: string, question: string) {
    if (window.confirm(question)) operate('/' + action, reason)
  }
  return <section className="box grid gap-4">
    <h3>Review decision</h3>
    {!ready && <p>Verify both proofs to enable approval.</p>}
    <label className="field">Reason for customer
      <textarea rows={3} maxLength={500} value={reason} onChange={e => setReason(e.target.value)}
        placeholder="Required for correction or rejection" />
    </label>
    <div className="row">
      <button className="primary" disabled={!ready} onClick={() => confirmAction('approve', 'Approve this application permanently?')}>Approve</button>
      <button disabled={!reason.trim()} onClick={() => confirmAction('correction', 'Return to customer for corrections?')}>Request correction</button>
      <button disabled={!reason.trim()} onClick={() => confirmAction('reject', 'Reject this application permanently?')}>Reject application</button>
    </div>
  </section>
}

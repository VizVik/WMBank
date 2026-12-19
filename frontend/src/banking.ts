import { useEffect, useState } from 'react'
import { api, explain } from './api'

export const statuses = ['Draft', 'Submitted', 'UnderReview', 'NeedsCorrection', 'Approved', 'Rejected'] as const
export type Status = typeof statuses[number]
export type Product = {
  id: number
  name: string
  description: string
  productType: 'Savings' | 'Card' | 'Loan'
  requiredDocuments: string[]
}
export type Summary = { id: string; reference: string; product: string; status: Status; updatedAtUtc: string }
export type Fields = {
  purpose: string | null
  occupation: string | null
  employmentType: string | null
  amount: number | null
  tenureMonths: number | null
}
export type Detail = {
  id: string
  reference: string
  status: Status
  version: string
  product: Product
  fields: Fields
  customer: { fullName: string; email: string; address: string; phoneNumber: string; city: string; postalCode: string }
  decisionReason: string | null
  documents: { id: string; documentType: string; fileName: string; verificationStatus: string; remarks: string | null }[]
  history: { newStatus: Status; reason: string; changedAtUtc: string }[]
}
export type Notice = {
  id: string; title: string; message: string; createdAtUtc: string
  readAtUtc: string | null; relatedApplicationId: string
}

export function label(value: string) {
  return value.replace(/([a-z])([A-Z])/g, '$1 $2')
}

export function date(value: string) {
  return new Date(value).toLocaleString()
}

export function useResource<T>(path: string): { data?: T; error?: string } {
  const [result, setResult] = useState<{ path: string; data?: T; error?: string }>()
  useEffect(() => {
    let active = true
    api<T>(path).then(data => {
      if (active) setResult({ path, data })
    }).catch(err => {
      if (active) setResult({ path, error: explain(err) })
    })
    return () => { active = false }
  }, [path])
  return result?.path === path ? result : {}
}

export function useAction() {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  async function run(action: () => Promise<void>) {
    setBusy(true)
    setError('')
    try {
      await action()
    } catch (err) {
      setError(explain(err))
    } finally {
      setBusy(false)
    }
  }
  return { busy, error, run }
}

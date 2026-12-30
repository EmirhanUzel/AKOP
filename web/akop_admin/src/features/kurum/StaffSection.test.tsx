import { fireEvent, render, screen } from '@testing-library/react'
import { expect, it } from 'vitest'
import { mockFetch } from '../../test/mockFetch'
import StaffSection from './StaffSection'

const STAFF = '/identity/api/Users/my-institution/field-staff'
const MANAGERS = '/identity/api/Users/my-institution/department-managers'

function fill() {
  for (const [label, value] of [['Ad', 'Ayşe'], ['Soyad', 'Kaya'], ['E-posta', 'ayse@akop.test'], ['Geçici şifre', 'Gizli123!']]) {
    fireEvent.change(screen.getByLabelText(label), { target: { value } })
  }
}

it('saha personeli ekler ve listeye düşer; birim seçilince birim hesabı açar', async () => {
  let staff: unknown[] = []
  const sent: Record<string, unknown> = {}
  mockFetch({
    [`GET ${STAFF}`]: () => ({ json: staff }),
    'GET /institution/api/Organizations/me/departments': { json: [{ id: 'd1', name: 'Fen İşleri', categoryCodes: [] }] },
    [`POST ${STAFF}`]: (init) => {
      sent.staff = JSON.parse(init.body as string)
      staff = [{ id: 's1', fullName: 'Ayşe Kaya', email: 'ayse@akop.test' }]
      return { status: 201, text: 'Saha personeli oluşturuldu.' }
    },
    [`POST ${MANAGERS}`]: (init) => {
      sent.manager = JSON.parse(init.body as string)
      return { status: 201, text: 'Birim hesabı oluşturuldu.' }
    },
  })
  const account = { firstName: 'Ayşe', lastName: 'Kaya', email: 'ayse@akop.test', password: 'Gizli123!' }
  render(<StaffSection token="t" onSignOut={() => {}} />)
  await screen.findByText('Henüz saha personeli yok.')

  fireEvent.click(screen.getByRole('button', { name: 'Hesabı aç' }))
  expect(screen.getByText('Ad zorunludur.')).toBeTruthy()
  fill()
  fireEvent.click(screen.getByRole('button', { name: 'Hesabı aç' }))
  expect(await screen.findByText('Ayşe Kaya için hesap açıldı.')).toBeTruthy()
  expect(await screen.findByText('Ayşe Kaya')).toBeTruthy()
  expect(sent.staff).toEqual(account)

  fireEvent.change(screen.getByLabelText('Hesap türü'), { target: { value: 'd1' } })
  fill()
  fireEvent.click(screen.getByRole('button', { name: 'Hesabı aç' }))
  await expect.poll(() => sent.manager).toEqual({ ...account, departmentId: 'd1' })
})

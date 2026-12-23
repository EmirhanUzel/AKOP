import { fireEvent, render, screen } from '@testing-library/react'
import { afterEach, expect, it } from 'vitest'
import ThemeToggle from './ThemeToggle'

afterEach(() => {
  delete document.documentElement.dataset.theme
  localStorage.removeItem('akop_theme')
})

it('karanlık moda geçer, geri döner ve tercihi saklar', () => {
  render(<ThemeToggle />)
  fireEvent.click(screen.getByRole('button', { name: 'Karanlık mod' }))
  expect(document.documentElement.dataset.theme).toBe('dark')
  expect(localStorage.getItem('akop_theme')).toBe('dark')

  fireEvent.click(screen.getByRole('button', { name: 'Açık mod' }))
  expect(document.documentElement.dataset.theme).toBe('light')
  expect(localStorage.getItem('akop_theme')).toBe('light')
})

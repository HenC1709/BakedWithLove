import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './styles/tokens.css'
import './styles/base.css'
import { App } from './App'
import { AdminPage } from './components/admin/AdminPage'
import { LegalPage } from './components/LegalPage'
import { legalDocuments } from './data/legal'

const root = document.getElementById('root')
if (!root) throw new Error('Falta el contenedor de React.')

const admin = location.pathname === '/admin'
const slug = admin ? null : new URLSearchParams(location.search).get('documento')
const draft = legalDocuments.find(item => item.slug === slug)
if (admin) document.title = 'Administración | BakedWithLove'
if (draft) document.title = draft.title + ' | BakedWithLove'
createRoot(root).render(
  <StrictMode>{admin ? <AdminPage /> : draft ? <LegalPage document={draft} /> : <App />}</StrictMode>,
)

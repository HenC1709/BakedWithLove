import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './styles/tokens.css'
import './styles/base.css'
import { App } from './App'
import { LegalPage } from './components/LegalPage'
import { legalDocuments } from './data/legal'

const root = document.getElementById('root')
if (!root) throw new Error('Falta el contenedor de React.')

const slug = new URLSearchParams(location.search).get('documento')
const draft = legalDocuments.find(item => item.slug === slug)
if (draft) document.title = draft.title + ' | BakedWithLove'
createRoot(root).render(
  <StrictMode>{draft ? <LegalPage document={draft} /> : <App />}</StrictMode>,
)

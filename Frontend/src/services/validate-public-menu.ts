import { productCategories } from '../models/product'
import type { MenuProduct, PublicMenu } from '../models/public-menu'
import type { TimeSlot } from './menu-schedule'

function record(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value)
}

function text(value: unknown): value is string {
  return typeof value === 'string' && value.trim().length > 0
}

function id(value: unknown): value is string {
  return text(value) && /^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i.test(value)
    && value !== '00000000-0000-0000-0000-000000000000'
}

function count(value: unknown) {
  return typeof value === 'number' && Number.isSafeInteger(value) && value >= 0
}

function slot(value: unknown): value is TimeSlot {
  return value === 'morning' || value === 'midday' || value === 'afternoon'
}

function date(value: unknown): value is string {
  if (!text(value) || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return false
  const parsed = new Date(value)
  return Number.isFinite(parsed.getTime()) && parsed.toISOString().startsWith(value)
}

function utc(value: unknown) {
  return text(value) && date(value.slice(0, 10))
    && /^T([01]\d|2[0-3]):[0-5]\d:[0-5]\d(\.\d{1,7})?Z$/.test(value.slice(10))
}

function time(value: unknown) {
  return text(value) && /^([01]\d|2[0-3]):[0-5]\d$/.test(value)
}

function service(value: unknown): value is PublicMenu['service'] {
  if (!record(value) || value.timeZone !== 'America/Bogota' || !date(value.localDate)
    || !utc(value.nextChangeAt) || typeof value.isOpen !== 'boolean'
    || (value.isOpen ? !slot(value.activeSlot) : value.activeSlot !== null)) return false

  const { today, weeklyHours } = value
  if (!record(today) || typeof today.isExceptional !== 'boolean') return false
  const hours = [today.opens, today.closes, today.middayStarts, today.afternoonStarts]
  if (!hours.every(time) && !(hours.every(hour => hour === null) && !value.isOpen)) return false
  return Array.isArray(weeklyHours) && weeklyHours.length === 7
    && weeklyHours.every((day: unknown, index) => record(day) && day.weekday === index
      && ((day.opens === null && day.closes === null) || (time(day.opens) && time(day.closes))))
}

function photo(value: unknown) {
  return value === null || (record(value) && id(value.id) && text(value.alt)
    && value.thumbnailUrl === `/api/photos/${value.id}/thumbnail`
    && value.fullUrl === `/api/photos/${value.id}/full`)
}

function category(value: unknown): value is PublicMenu['categories'][number] {
  return record(value) && text(value.id) && Object.hasOwn(productCategories, value.id) && text(value.name)
}

function product(value: unknown): value is MenuProduct {
  return record(value) && id(value.id) && text(value.name) && text(value.description)
    && text(value.category) && Object.hasOwn(productCategories, value.category)
    && count(value.priceCop) && photo(value.photo)
    && (value.availability === 'available' || value.availability === 'soldOut')
    && Array.isArray(value.slots) && value.slots.length > 0 && value.slots.every(slot)
    && new Set(value.slots).size === value.slots.length
    && ['ingredients', 'allergens'].every(key => !(key in value) || typeof value[key] === 'string')
    && ['vegetarian', 'vegan'].every(key => !(key in value) || typeof value[key] === 'boolean')
}

export function isPublicMenu(value: unknown): value is PublicMenu {
  if (!record(value) || !id(value.revisionId) || !count(value.sequence) || !utc(value.asOf)
    || !service(value.service)) return false

  const { products, categories } = value
  if (!Array.isArray(products) || !products.every(product)
    || !Array.isArray(categories) || !categories.every(category)) return false

  const represented = new Set(products.map(item => item.category))
  return new Set(products.map(item => item.id)).size === products.length
    && categories.length === represented.size && categories.every(item => represented.delete(item.id))
}

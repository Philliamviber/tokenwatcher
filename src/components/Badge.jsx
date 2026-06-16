import { CATEGORY_META } from '../lib/data.js';

export default function Badge({ category }) {
  const meta = CATEGORY_META[category] ?? { label: category, badgeClass: 'badge-guess' };
  return <span className={'badge ' + meta.badgeClass}>{meta.label}</span>;
}

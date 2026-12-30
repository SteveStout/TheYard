/**
 * Does:      Draws the Live tab's one row of filters in the inventory filter bar's controls: a search on title and
 *            version, then status, area, review and sort, and under them the count line ("6 of 30 versions shown ·
 *            as of 2:58 PM Central"). On a phone the row waits behind the Filter and sort button.
 * Does not:  Filter anything (factoryFilter.ts does) or keep the choice past the visit.
 * Used by:   FactoryLive.
 */
import {
  AREA_CHOICES,
  REVIEW_CHOICES,
  SORT_CHOICES,
  STATUS_CHOICES,
  type FactoryFilter,
} from '../../../lib/factoryFilter';
import bar from '../../inventory/FilterBar/FilterBar.module.css';
import styles from './FactoryFilters.module.css';

/** One select of the row. */
function Choice<T extends string>({
  label,
  value,
  choices,
  onChange,
}: {
  label: string;
  value: T;
  choices: readonly (readonly [T, string])[];
  onChange: (value: T) => void;
}) {
  return (
    <select
      className={`${bar.select} ${styles.select}`}
      aria-label={label}
      value={value}
      onChange={(event) => onChange(event.target.value as T)}
    >
      {choices.map(([key, words]) => (
        <option key={key} value={key}>
          {words}
        </option>
      ))}
    </select>
  );
}

export function FactoryFilters({
  filter,
  count,
  open,
  onChange,
}: {
  filter: FactoryFilter;
  count: string;
  /** Shown on a phone: the Filter and sort button opened it. */
  open: boolean;
  onChange: (filter: FactoryFilter) => void;
}) {
  return (
    <section
      id="factory-filters"
      className={`op-glass ${styles.filters} ${open ? styles.open : ''}`}
      aria-label="Search and filters"
      data-mock="factory-filters"
    >
      <input
        type="search"
        className={`${bar.searchInput} ${styles.search}`}
        placeholder="Search versions and titles…"
        aria-label="Search versions and titles"
        value={filter.q}
        onChange={(event) => onChange({ ...filter, q: event.target.value })}
      />
      <Choice
        label="Status"
        value={filter.status}
        choices={STATUS_CHOICES}
        onChange={(status) => onChange({ ...filter, status })}
      />
      <Choice
        label="Area"
        value={filter.area}
        choices={AREA_CHOICES}
        onChange={(area) => onChange({ ...filter, area })}
      />
      <Choice
        label="Review"
        value={filter.review}
        choices={REVIEW_CHOICES}
        onChange={(review) => onChange({ ...filter, review })}
      />
      <Choice
        label="Sort"
        value={filter.sort}
        choices={SORT_CHOICES}
        onChange={(sort) => onChange({ ...filter, sort })}
      />
      <p className={`${bar.count} ${styles.count}`} role="status">
        {count}
      </p>
    </section>
  );
}

export default function Legend({ items }) {
  return (
    <div className="legend-row">
      {items.map((item) => (
        <span className="legend-dot" key={item.label}>
          <span className="legend-swatch" style={{ background: item.color }} />
          {item.label}
        </span>
      ))}
    </div>
  );
}

const label = (key) => key.replace(/([a-z0-9])([A-Z])/g, "$1 $2").replace(/^./, (c) => c.toUpperCase());

export async function createAdminReportPdf(report, from, to) {
  const [{ jsPDF }, { autoTable }] = await Promise.all([
    import("jspdf"),
    import("jspdf-autotable"),
  ]);
  const doc = new jsPDF({ unit: "mm", format: "a4" });
  const width = doc.internal.pageSize.getWidth();
  const height = doc.internal.pageSize.getHeight();
  const margin = 15;
  let y = 42;
  doc.setFontSize(9);
  doc.setTextColor(90, 100, 110);
  doc.text("Selected period applies to activity trends and application metrics.", margin, 29);
  doc.text("Platform totals, ATS and company performance reflect current overall data.", margin, 34);
  const table = (title, headers, rows) => {
    if (!rows.length) return;
    if (y > height - 45) { doc.addPage(); y = 27; }
    doc.setFontSize(13);
    doc.setTextColor(19, 65, 78);
    doc.text(title, margin, y);
    autoTable(doc, {
      startY: y + 4, head: [headers], body: rows,
      margin: { top: 27, bottom: 18, left: margin, right: margin },
      styles: { fontSize: 9, cellPadding: 3, overflow: "linebreak" },
      headStyles: { fillColor: [19, 65, 78] },
      alternateRowStyles: { fillColor: [240, 247, 248] },
    });
    y = doc.lastAutoTable.finalY + 10;
  };

  for (const [section, values] of Object.entries(report)) {
    if (!values || typeof values !== "object") continue;
    const rows = Array.isArray(values) ? values : null;
    if (rows) {
      const keys = Object.keys(rows[0] || {}).filter((key) => !key.toLowerCase().endsWith("id"));
      if (keys.length) table(label(section), keys.map(label), rows.map((row) => keys.map((key) => String(row[key] ?? ""))));
      continue;
    }
    const metrics = Object.entries(values).filter(([, value]) => value == null || typeof value !== "object");
    table(label(section), ["Metric", "Value"], metrics.map(([key, value]) => [label(key), String(value ?? "—")]));
    for (const [key, items] of Object.entries(values)) {
      if (!Array.isArray(items) || !items.length) continue;
      const columns = Object.keys(items[0]);
      table(`${label(section)} — ${label(key)}`, columns.map(label), items.map((item) => columns.map((column) => String(item[column] ?? ""))));
    }
  }
  const pages = doc.getNumberOfPages();
  for (let page = 1; page <= pages; page++) {
    doc.setPage(page);
    doc.setFillColor(19, 65, 78);
    doc.rect(0, 0, width, 22, "F");
    doc.setTextColor(255, 255, 255);
    doc.setFontSize(15);
    doc.text("AI-Hire | Recruitment Report", margin, 10);
    doc.setFontSize(9);
    doc.text(`${from} to ${to}`, margin, 17);
    doc.setTextColor(90, 100, 110);
    doc.text(`Generated ${new Date().toLocaleDateString()} | Page ${page} of ${pages}`, margin, height - 8);
  }
  return doc;
}

export async function downloadAdminReport(report, from, to) {
  const doc = await createAdminReportPdf(report, from, to);
  doc.save(`AI-Hire-Report-${from}-to-${to}.pdf`);
}

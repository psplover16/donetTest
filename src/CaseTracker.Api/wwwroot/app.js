// 簡易申請案件追蹤系統前端：純 HTML/CSS/JS，用 fetch 呼叫後端 REST API。
// 資料流：按鈕事件 -> fetch('/api/cases') -> Controller -> Repository -> 參數化 T-SQL
//        -> JSON 回傳 -> 本檔把資料渲染進表格。

const $ = (id) => document.getElementById(id);
let categories = [];
let currentCases = [];

function showMessage(text, isError = false) {
  const el = $('message');
  el.textContent = text;
  el.classList.toggle('error', isError);
}

// 把使用者輸入塞進 innerHTML 前先跳脫，避免 XSS（跨站腳本攻擊）。
function escapeHtml(value) {
  return String(value ?? '')
    .replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;').replaceAll("'", '&#39;');
}

async function api(path, options = {}) {
  const response = await fetch(path, {
    headers: { 'Content-Type': 'application/json' },
    ...options
  });
  if (response.status === 204) return null;              // DELETE 成功，無內容
  const data = await response.json().catch(() => null);
  if (!response.ok) {
    throw new Error(data?.message ?? `請求失敗（HTTP ${response.status}）`);
  }
  return data;
}

async function loadCategories() {
  categories = await api('/api/categories');
  const options = categories
    .map(c => `<option value="${c.id}">${escapeHtml(c.name)}</option>`)
    .join('');
  $('categoryId').innerHTML = options;
  $('categoryFilter').innerHTML = `<option value="">全部</option>` + options;
}

async function loadStats() {
  const stats = await api('/api/cases/stats');
  $('stats').innerHTML =
    `<span class="stat">總計 ${stats.total} 件</span>` +
    stats.items.map(s =>
      `<span class="stat">${escapeHtml(s.status)}：${s.count} 件（$${Number(s.totalAmount).toLocaleString()}）</span>`
    ).join('');
}

async function loadCases() {
  const params = new URLSearchParams();
  if ($('keyword').value.trim()) params.set('keyword', $('keyword').value.trim());
  if ($('statusFilter').value) params.set('status', $('statusFilter').value);
  if ($('categoryFilter').value) params.set('categoryId', $('categoryFilter').value);

  currentCases = await api('/api/cases?' + params.toString());
  $('caseRows').innerHTML = currentCases.map(c => `
    <tr>
      <td>${escapeHtml(c.caseNo)}</td>
      <td>${escapeHtml(c.title)}</td>
      <td>${escapeHtml(c.applicantName)}</td>
      <td>${escapeHtml(c.categoryName)}</td>
      <td><span class="badge">${escapeHtml(c.status)}</span></td>
      <td>${c.priority}</td>
      <td>$${Number(c.amount).toLocaleString()}</td>
      <td>${new Date(c.createdAt).toLocaleString('zh-TW')}</td>
      <td>
        <button type="button" class="secondary" data-edit="${c.id}">編輯</button>
        <button type="button" class="danger" data-delete="${c.id}">刪除</button>
      </td>
    </tr>`).join('') || '<tr><td colspan="9">查無案件。</td></tr>';
}

async function refresh(message) {
  await Promise.all([loadCases(), loadStats()]);
  if (message) showMessage(message);
}

function fillForm(item) {
  $('editingId').value = item.id;
  $('title').value = item.title;
  $('applicantName').value = item.applicantName;
  $('categoryId').value = item.categoryId;
  $('status').value = item.status;
  $('priority').value = item.priority;
  $('amount').value = item.amount;
  $('description').value = item.description ?? '';
  $('formTitle').textContent = `編輯案件（${item.caseNo}）`;
  $('cancelEditBtn').hidden = false;
  window.scrollTo({ top: document.body.scrollHeight, behavior: 'smooth' });
}

function resetForm() {
  $('caseForm').reset();
  $('editingId').value = '';
  $('amount').value = 0;
  $('formTitle').textContent = '新增案件';
  $('cancelEditBtn').hidden = true;
}

$('caseForm').addEventListener('submit', async (event) => {
  event.preventDefault();
  const payload = {
    title: $('title').value,
    applicantName: $('applicantName').value,
    categoryId: Number($('categoryId').value),
    status: $('status').value,
    priority: Number($('priority').value),
    amount: Number($('amount').value),
    description: $('description').value.trim() || null
  };
  try {
    const id = $('editingId').value;
    if (id) {
      await api(`/api/cases/${id}`, { method: 'PUT', body: JSON.stringify(payload) });
      await refresh('案件已更新。');
    } else {
      await api('/api/cases', { method: 'POST', body: JSON.stringify(payload) });
      await refresh('案件已新增。');
    }
    resetForm();
  } catch (err) {
    showMessage(err.message, true);
  }
});

$('caseRows').addEventListener('click', async (event) => {
  const editId = event.target.dataset.edit;
  const deleteId = event.target.dataset.delete;
  if (editId) {
    const item = currentCases.find(c => c.id === Number(editId));
    if (item) fillForm(item);
  }
  if (deleteId && confirm('確定要刪除這筆案件嗎？')) {
    try {
      await api(`/api/cases/${deleteId}`, { method: 'DELETE' });
      await refresh('案件已刪除。');
    } catch (err) {
      showMessage(err.message, true);
    }
  }
});

$('searchBtn').addEventListener('click', () =>
  loadCases().then(() => showMessage('查詢完成。')).catch(err => showMessage(err.message, true)));
$('keyword').addEventListener('keydown', (event) => {
  if (event.key === 'Enter') $('searchBtn').click();
});
$('resetBtn').addEventListener('click', () => {
  $('keyword').value = '';
  $('statusFilter').value = '';
  $('categoryFilter').value = '';
  loadCases().catch(err => showMessage(err.message, true));
});
$('cancelEditBtn').addEventListener('click', resetForm);

(async () => {
  try {
    await loadCategories();
    await refresh();
  } catch (err) {
    showMessage('載入失敗：' + err.message + '（請確認已執行 db/init.sql 且 API 正在執行）', true);
  }
})();

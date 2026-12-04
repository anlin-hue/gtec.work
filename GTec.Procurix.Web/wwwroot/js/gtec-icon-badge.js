(() => {
    'use strict';

    const selector = '.gtec-icon-badge';

    // Badge icon resolution order:
    // 1. data-badge-icon / data-icon explicitly supplied by the page.
    // 2. Exact business code or display text mapping.
    // 3. Semantic keyword mapping.
    // 4. Default tag icon.
    // The mappings cover current CodeList, product types and application roles.
    const exactIconMap = new Map(Object.entries({
        // Common workflow/status codes
        DRAFT: 'ki-notepad', 草稿: 'ki-notepad',
        NOT_STARTED: 'ki-time', 尚未開始: 'ki-time', 未開始: 'ki-time',
        PLANNING: 'ki-route', 規劃中: 'ki-route',
        IN_PROGRESS: 'ki-loading', ACTIVE: 'ki-loading', EXECUTING: 'ki-loading',
        進行中: 'ki-loading', 執行中: 'ki-loading', 使用中: 'ki-loading',
        PENDING: 'ki-time', REVIEWING: 'ki-eye', SUBMITTED: 'ki-send',
        暫停中: 'ki-time', 審核中: 'ki-eye', 已送審: 'ki-send', 待審核: 'ki-time', 待驗證: 'ki-time',
        APPROVED: 'ki-check-circle', APPROVED_ITEM: 'ki-check-circle', VALIDATED: 'ki-check-circle',
        已核准: 'ki-check-circle', 已驗證: 'ki-check-circle', 完整: 'ki-check-circle', 已套用: 'ki-check-circle',
        COMPLETED: 'ki-check-circle', CLOSED: 'ki-check-circle', IMPORTED: 'ki-check-circle',
        已完成: 'ki-check-circle', 完工: 'ki-check-circle', 已結案: 'ki-check-circle', 已匯入: 'ki-check-circle',
        SIGNED: 'ki-signature', CONTRACTED: 'ki-signature', 已簽約: 'ki-signature',
        INVOICED: 'ki-document', 已開發票: 'ki-document',
        PAID: 'ki-wallet', 已付款: 'ki-wallet', 已收款: 'ki-wallet',
        PAYABLE: 'ki-wallet', 待付款: 'ki-wallet',
        LOCKED: 'ki-lock', 已鎖定: 'ki-lock',
        DELAYED: 'ki-information-2', 延遲: 'ki-information-2',
        CANCELLED: 'ki-cross-circle', TERMINATED: 'ki-cross-circle', EXPIRED: 'ki-cross-circle', INVALID: 'ki-cross-circle',
        已取消: 'ki-cross-circle', 已終止: 'ki-cross-circle', 已到期: 'ki-cross-circle', 資料錯誤: 'ki-cross-circle', 解約: 'ki-cross-circle',
        AVAILABLE: 'ki-check', READY: 'ki-check', 可分配: 'ki-check', 可匯入: 'ki-check',
        ASSIGNED: 'ki-user-tick',
        SKIPPED: 'ki-arrow-right', 已略過: 'ki-arrow-right',
        STAGED: 'ki-save-2', 已暫存: 'ki-save-2',

        // Product types
        MATERIAL: 'ki-cube-3', 工程材料: 'ki-cube-3', 材料: 'ki-cube-3',
        PRODUCT: 'ki-shop', 一般商品: 'ki-shop', 商品: 'ki-shop',
        EQUIPMENT: 'ki-monitor-mobile', 設備: 'ki-monitor-mobile',
        CONSUMABLE: 'ki-package', 耗材: 'ki-package',
        SOFTWARE: 'ki-code', 軟體: 'ki-code', 軟體授權: 'ki-code',
        SERVICE: 'ki-wrench', 服務: 'ki-wrench',

        // Roles from dbo.AspNetRoles and project member roles
        SYSTEM_ADMINISTRATOR: 'ki-shield-tick', 系統管理員: 'ki-shield-tick',
        ADMIN: 'ki-setting-2', 管理員: 'ki-setting-2',
        MANAGER: 'ki-people', 管理者: 'ki-people',
        USER: 'ki-user-tick', 一般使用者: 'ki-user-tick',
        FINANCE: 'ki-dollar', 財務人員: 'ki-dollar', 財務窗口: 'ki-dollar',
        PROCUREMENT: 'ki-basket', PURCHASING: 'ki-basket', 採購人員: 'ki-basket', 採購窗口: 'ki-basket',
        AUDITOR: 'ki-search-list', 稽核人員: 'ki-search-list',
        EXECUTIVE: 'ki-chart-line-up', 高階主管: 'ki-chart-line-up',
        IT_ASSET_ADMINISTRATOR: 'ki-monitor-mobile', 'IT 資產管理員': 'ki-monitor-mobile',
        GENERAL_AFFAIRS: 'ki-office-bag', 總務人員: 'ki-office-bag',
        ISO_DOCUMENT_EDITOR: 'ki-document', 'ISO 文件編輯人員': 'ki-document',
        INTERNAL_DOCUMENT_EDITOR: 'ki-document', 人事文件編輯人員: 'ki-document',
        PORTAL_EDITOR: 'ki-pencil', 首頁內容編輯人員: 'ki-pencil',
        PROJECT_SUPERVISOR: 'ki-people', 專案主管: 'ki-people',
        PM: 'ki-people', 專案經理: 'ki-people',
        SITE_MANAGER: 'ki-home-2', 工地主任: 'ki-home-2',
        ASSISTANT: 'ki-notepad-edit', 專案助理: 'ki-notepad-edit',
        ENGINEER: 'ki-wrench', 專案工程師: 'ki-wrench',
        COST_CONTROL: 'ki-chart', 成控人員: 'ki-chart',
        QAQC: 'ki-shield-search', 品管人員: 'ki-shield-search',
        SAFETY: 'ki-shield-cross', 安衛人員: 'ki-shield-cross',
        DOCUMENT_CONTROL: 'ki-document', 文件管制: 'ki-document',
        SALES: 'ki-handcart', 業務窗口: 'ki-handcart',
        VIEWER: 'ki-eye', 專案檢視者: 'ki-eye',

        // Project and procurement types
        CONTRACT: 'ki-document', 合約階段: 'ki-document',
        DESIGN: 'ki-design', 設計階段: 'ki-design',
        CONSTRUCTION: 'ki-wrench', 施工階段: 'ki-wrench',
        TESTING: 'ki-check-square', 測試驗收: 'ki-check-square',
        CLOSEOUT: 'ki-archive', 結案階段: 'ki-archive',
        OWNER: 'ki-crown', '上包合約 / 業主合約': 'ki-crown',
        SUBCONTRACT: 'ki-people', '下包合約 / 分包合約': 'ki-people',
        PURCHASE: 'ki-basket', 採購合約: 'ki-basket',
        SUPPLIER: 'ki-delivery', 材料供應商: 'ki-delivery',
        SUBCONTRACTOR: 'ki-wrench', 施工廠商: 'ki-wrench',
        CONSULTANT: 'ki-message-question', 顧問廠商: 'ki-message-question',
        MANUFACTURER: 'ki-factory', 製造商: 'ki-factory',
        AGENT: 'ki-people', 代理商: 'ki-people',

        // Generic permission/result labels
        允許: 'ki-check-circle', 可見: 'ki-eye', 有效成員: 'ki-user-tick', 已存在: 'ki-check', 既有: 'ki-check',
        拒絕: 'ki-cross-circle', 不可見: 'ki-eye-slash', 非專案成員: 'ki-user-cross', 未生效: 'ki-information-2',
        額外授權: 'ki-key', 待補權限: 'ki-key-square', 待執行SQL: 'ki-code', 待執行_SQL: 'ki-code',
        啟用: 'ki-check-circle', 停用: 'ki-cross-circle', 是: 'ki-check', 否: 'ki-cross'
    }));

    const keywordIconRules = [
        [/錯誤|失敗|無效|異常|拒絕|取消|終止|到期|未得標|不可/, 'ki-cross-circle'],
        [/完成|完工|核准|通過|成功|有效|已存在|已套用|可用|可分配|得標/, 'ki-check-circle'],
        [/等待|待|審核|送審|暫停|尚未|未開始/, 'ki-time'],
        [/進行|執行|使用中|處理中/, 'ki-loading'],
        [/警告|延遲|注意|額外/, 'ki-information-2'],
        [/鎖定|唯讀|保護/, 'ki-lock'],
        [/角色|人員|使用者|成員|主管|經理|窗口/, 'ki-profile-user'],
        [/權限|授權|Permission|Role/i, 'ki-key'],
        [/專案|Project/i, 'ki-briefcase'],
        [/合約|Contract/i, 'ki-document'],
        [/請購|採購|詢價|報價|Purchase|Procurement/i, 'ki-basket'],
        [/付款|收款|金額|財務|預算|成本|發票|TWD|USD|EUR/i, 'ki-dollar'],
        [/檔案|文件|附件|Document|File/i, 'ki-document'],
        [/圖片|照片|Image|Photo/i, 'ki-picture'],
        [/軟體|Software|License/i, 'ki-code'],
        [/設備|資產|Asset|電腦|螢幕/i, 'ki-monitor-mobile'],
        [/材料|物料|品項|SKU|商品|庫存/i, 'ki-cube-3'],
        [/廠商|供應商|Vendor/i, 'ki-delivery'],
        [/地點|辦公室|工地|倉庫|Location/i, 'ki-geolocation'],
        [/日期|時間|Date|Time/i, 'ki-calendar'],
        [/新增|追加|Add|New/i, 'ki-plus-circle'],
        [/刪除|追減|Delete|Remove/i, 'ki-minus-circle'],
        [/搜尋|查詢|Search/i, 'ki-magnifier'],
        [/數量|項$|筆$|Count/i, 'ki-hashtag'],
        [/百分比|%/, 'ki-percentage']
    ];

    function normalize(value) {
        return String(value ?? '')
            .replace(/\s+/g, ' ')
            .trim();
    }

    function mapKey(value) {
        return normalize(value).replace(/[：:]/g, '').toUpperCase();
    }

    function resolveIcon(badge) {
        const explicit = normalize(badge.dataset.badgeIcon || badge.dataset.icon);
        if (explicit) {
            return explicit.startsWith('ki-') ? explicit : `ki-${explicit}`;
        }

        const code = normalize(badge.dataset.badgeCode || badge.dataset.code || badge.getAttribute('value'));
        const text = normalize(badge.textContent);
        const candidates = [code, text, text.replace(/\s*\([^)]*\)\s*$/, '')].filter(Boolean);

        for (const candidate of candidates) {
            const key = mapKey(candidate);
            if (exactIconMap.has(key)) {
                return exactIconMap.get(key);
            }
            if (exactIconMap.has(candidate)) {
                return exactIconMap.get(candidate);
            }
        }

        const semanticText = `${code} ${text}`.trim();
        for (const [pattern, icon] of keywordIconRules) {
            if (pattern.test(semanticText)) {
                return icon;
            }
        }

        return 'ki-price-tag';
    }

    function decorate(root) {
        const badges = [];

        if (root instanceof Element && root.matches(selector)) {
            badges.push(root);
        }

        if (root.querySelectorAll) {
            badges.push(...root.querySelectorAll(selector));
        }

        for (const badge of badges) {
            let icon = badge.querySelector(':scope > .gtec-icon-badge__icon');
            const existingIcon = badge.querySelector(':scope > i[class*="ki-"]:not(.gtec-icon-badge__icon), :scope > svg');

            // A page-supplied icon is authoritative and must not be duplicated.
            if (existingIcon) {
                continue;
            }

            const resolvedIcon = resolveIcon(badge);
            if (!icon) {
                icon = document.createElement('i');
                icon.className = 'gtec-icon-badge__icon ki-filled text-[0.9em] shrink-0';
                icon.setAttribute('aria-hidden', 'true');
                badge.prepend(icon);
            }

            for (const className of [...icon.classList]) {
                if (className.startsWith('ki-') && className !== 'ki-filled' && className !== 'ki-outline') {
                    icon.classList.remove(className);
                }
            }
            icon.classList.add(resolvedIcon);
            badge.dataset.resolvedBadgeIcon = resolvedIcon;
        }
    }

    function start() {
        decorate(document);

        const observer = new MutationObserver((mutations) => {
            for (const mutation of mutations) {
                if (mutation.type === 'characterData' && mutation.target.parentElement) {
                    decorate(mutation.target.parentElement.closest(selector) || mutation.target.parentElement);
                    continue;
                }

                for (const node of mutation.addedNodes) {
                    if (node.nodeType === Node.ELEMENT_NODE) {
                        decorate(node);
                    } else if (node.nodeType === Node.TEXT_NODE && node.parentElement) {
                        decorate(node.parentElement.closest(selector) || node.parentElement);
                    }
                }
            }
        });

        observer.observe(document.documentElement, {
            childList: true,
            subtree: true,
            characterData: true
        });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', start, { once: true });
    } else {
        start();
    }
})();

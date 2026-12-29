document.addEventListener('DOMContentLoaded', () => {
    // Form & Input elements
    const searchForm = document.getElementById('search-form');
    const folderInput = document.getElementById('folder-path');
    const QueryIdInput = document.getElementById('odd-id');
    
    // Buttons
    const btnSearch = document.getElementById('btn-search');
    const btnCancel = document.getElementById('btn-cancel');
    const btnCopyAll = document.getElementById('btn-copy-all');
    const copyAllText = document.getElementById('copy-all-text');
    const btnDownload = document.getElementById('btn-download');

    // Sample chip buttons
    const sampleFolder1 = document.getElementById('sample-folder-1');
    const sampleFolder2 = document.getElementById('sample-folder-2');
    const sampleQueryId1 = document.getElementById('sample-QueryId-1');
    const sampleQueryId2 = document.getElementById('sample-QueryId-2');
    const sampleQueryId3 = document.getElementById('sample-QueryId-3');

    // Progress elements
    const progressCard = document.getElementById('progress-card');
    const progressTitle = document.getElementById('progress-title');
    const progressPercent = document.getElementById('progress-percent');
    const progressBar = document.getElementById('progress-bar');
    const statFiles = document.getElementById('stat-files');
    const statCurrentFile = document.getElementById('stat-current-file');
    const statMatches = document.getElementById('stat-matches');
    const statElapsed = document.getElementById('stat-elapsed');

    // Alert Banner
    const alertBanner = document.getElementById('alert-banner');
    const alertMessage = document.getElementById('alert-message');

    // Results elements
    const resultsSection = document.getElementById('results-section');
    const summaryHeading = document.getElementById('summary-heading');
    const summaryBadge = document.getElementById('summary-badge');
    const summaryFolder = document.getElementById('summary-folder');
    const summaryQueryId = document.getElementById('summary-QueryId');
    const summaryDiscovered = document.getElementById('summary-discovered');
    const summaryScanned = document.getElementById('summary-scanned');
    const summarySkipped = document.getElementById('summary-skipped');
    const summaryMatches = document.getElementById('summary-matches');
    const summaryTime = document.getElementById('summary-time');
    
    const skippedPanel = document.getElementById('skipped-files-panel');
    const skippedList = document.getElementById('skipped-files-list');
    const matchesContainer = document.getElementById('matches-container');
    const emptyState = document.getElementById('empty-state');
    const emptyDetails = document.getElementById('empty-details');

    // State
    let activeEventSource = null;
    let searchStartTime = null;
    let elapsedTimer = null;
    let accumulatedMatches = [];
    let skippedFiles = [];
    let currentSearchQuery = { folderPath: '', QueryId: '' };

    // Setup sample chip clicks
    sampleFolder1.addEventListener('click', () => {
        folderInput.value = 'C:\\Users\\demo-batch-01\\Downloads\\Demo Batch Logs\\DemoLogs\Batch-01-20260920\\';
        folderInput.focus();
    });

    sampleFolder2.addEventListener('click', () => {
        folderInput.value = 'C:\\Users\\demo-batch-01\\Downloads\\Demo Batch Logs\\DemoLogs\Batch-01-20260919_016\\';
        folderInput.focus();
    });

    sampleQueryId1.addEventListener('click', () => {
        QueryIdInput.value = 'order_timeout_504:over_0_5';
        QueryIdInput.focus();
    });

    sampleQueryId2.addEventListener('click', () => {
        QueryIdInput.value = 'order_timeout_504:over_0_5';
        QueryIdInput.focus();
    });

    sampleQueryId3.addEventListener('click', () => {
        QueryIdInput.value = 'order_timeout_504:over_0_5';
        QueryIdInput.focus();
    });

    // Form submit / search handler
    searchForm.addEventListener('submit', (e) => {
        e.preventDefault();
        startSearch();
    });

    btnSearch.addEventListener('click', () => {
        startSearch();
    });

    btnCancel.addEventListener('click', () => {
        cancelSearch();
    });

    function showAlert(message, type = 'danger') {
        alertBanner.className = `alert alert-${type}`;
        alertMessage.textContent = message;
        alertBanner.classList.remove('hidden');
    }

    function hideAlert() {
        alertBanner.classList.add('hidden');
    }

    function startSearch() {
        const folderPath = folderInput.value.trim();
        const QueryId = QueryIdInput.value.trim();

        hideAlert();

        if (!folderPath) {
            showAlert('Please specify a valid folder path.', 'warning');
            folderInput.focus();
            return;
        }

        if (!QueryId) {
            showAlert('Please specify an QueryId to search for.', 'warning');
            QueryIdInput.focus();
            return;
        }

        // Reset state
        currentSearchQuery = { folderPath, QueryId };
        accumulatedMatches = [];
        skippedFiles = [];
        matchesContainer.innerHTML = '';
        skippedList.innerHTML = '';
        skippedPanel.classList.add('hidden');
        emptyState.classList.add('hidden');
        resultsSection.classList.add('hidden');

        // Reset & show progress
        progressCard.classList.remove('hidden');
        progressTitle.textContent = 'Searching...';
        progressPercent.textContent = '0%';
        progressBar.style.width = '0%';
        statFiles.textContent = '0 / 0';
        statCurrentFile.textContent = '-';
        statMatches.textContent = '0';
        statElapsed.textContent = '0.0s';

        // Update button states
        btnSearch.disabled = true;
        btnCancel.disabled = false;
        btnCopyAll.disabled = true;
        btnDownload.disabled = true;

        searchStartTime = performance.now();
        elapsedTimer = setInterval(() => {
            const sec = ((performance.now() - searchStartTime) / 1000).toFixed(1);
            statElapsed.textContent = `${sec}s`;
        }, 100);

        // Connect to SSE stream
        const streamUrl = `/api/log-search/stream?folderPath=${encodeURIComponent(folderPath)}&QueryId=${encodeURIComponent(QueryId)}`;
        activeEventSource = new EventSource(streamUrl);

        activeEventSource.onmessage = (event) => {
            try {
                const data = JSON.parse(event.data);
                handleProgressUpdate(data);
            } catch (err) {
                console.error('Error parsing SSE data:', err, event.data);
            }
        };

        activeEventSource.onerror = (err) => {
            console.error('EventSource error:', err);
            if (activeEventSource) {
                activeEventSource.close();
                activeEventSource = null;
            }
            clearInterval(elapsedTimer);
            btnSearch.disabled = false;
            btnCancel.disabled = true;
            progressCard.classList.add('hidden');

            if (accumulatedMatches.length === 0) {
                showAlert('Failed to connect to search stream or folder does not exist.', 'danger');
            }
        };
    }

    function handleProgressUpdate(data) {
        // Update progress bar
        if (data.totalFiles > 0) {
            const pct = Math.min(100, Math.round((data.filesProcessed / data.totalFiles) * 100));
            progressPercent.textContent = `${pct}%`;
            progressBar.style.width = `${pct}%`;
            statFiles.textContent = `${data.filesProcessed} / ${data.totalFiles}`;
        }

        if (data.currentFile) {
            statCurrentFile.textContent = data.currentFile;
        }

        statMatches.textContent = data.currentMatches !== undefined ? data.currentMatches : accumulatedMatches.length;

        // If a new match was found
        if (data.latestMatch) {
            accumulatedMatches.push(data.latestMatch);
            renderMatchCard(data.latestMatch, currentSearchQuery.QueryId);
            btnCopyAll.disabled = false;
            btnDownload.disabled = false;
        }

        // If a file was skipped
        if (data.skippedFile) {
            skippedFiles.push(data.skippedFile);
            renderSkippedFile(data.skippedFile);
        }

        // If completed or cancelled
        if (data.isCompleted) {
            finishSearch(data.isCancelled);
        }
    }

    function finishSearch(isCancelled = false) {
        if (activeEventSource) {
            activeEventSource.close();
            activeEventSource = null;
        }

        clearInterval(elapsedTimer);
        const totalDurationSec = ((performance.now() - searchStartTime) / 1000).toFixed(2);

        btnSearch.disabled = false;
        btnCancel.disabled = true;
        progressCard.classList.add('hidden');

        // Populate Summary
        summaryHeading.textContent = isCancelled ? 'Search Cancelled' : 'Search Completed';
        summaryBadge.textContent = isCancelled ? 'Cancelled' : 'Completed';
        summaryBadge.className = isCancelled ? 'badge badge-warning' : 'badge badge-success';

        summaryFolder.textContent = currentSearchQuery.folderPath;
        summaryQueryId.textContent = currentSearchQuery.QueryId;
        summaryDiscovered.textContent = statFiles.textContent.split('/')[1]?.trim() || statFiles.textContent;
        summaryScanned.textContent = statFiles.textContent.split('/')[0]?.trim() || '0';
        summarySkipped.textContent = skippedFiles.length;
        summaryMatches.textContent = accumulatedMatches.length;
        summaryTime.textContent = `${totalDurationSec}s`;

        // Sort accumulated matches deterministically: by fileName (case-insensitive), then lineNumber
        accumulatedMatches.sort((a, b) => {
            const fileCmp = a.fileName.localeCompare(b.fileName, undefined, { sensitivity: 'base' });
            if (fileCmp !== 0) return fileCmp;
            return a.lineNumber - b.lineNumber;
        });

        // Re-render matches container so the final list is in deterministic order
        matchesContainer.innerHTML = '';
        accumulatedMatches.forEach(m => renderMatchCard(m, currentSearchQuery.QueryId));

        resultsSection.classList.remove('hidden');

        if (accumulatedMatches.length > 0) {
            btnCopyAll.disabled = false;
            btnDownload.disabled = false;
            emptyState.classList.add('hidden');
        } else {
            btnCopyAll.disabled = true;
            btnDownload.disabled = true;
            emptyState.classList.remove('hidden');
            emptyDetails.textContent = `Scanned ${summaryScanned.textContent} files. No log lines contain the exact QueryId: "${currentSearchQuery.QueryId}".`;
        }
    }

    function cancelSearch() {
        if (activeEventSource) {
            activeEventSource.close();
            activeEventSource = null;
        }
        finishSearch(true);
        showAlert('Search was cancelled by user.', 'warning');
    }

    function renderMatchCard(match, QueryId) {
        resultsSection.classList.remove('hidden');

        const card = document.createElement('div');
        card.className = 'match-card';

        const header = document.createElement('div');
        header.className = 'match-header';

        const meta = document.createElement('div');
        meta.className = 'match-meta';

        const fileBadge = document.createElement('span');
        fileBadge.className = 'match-badge match-badge-file';
        fileBadge.textContent = `File: ${match.fileName}`;

        const lineBadge = document.createElement('span');
        lineBadge.className = 'match-badge match-badge-line';
        lineBadge.textContent = `Line: ${match.lineNumber}`;

        meta.appendChild(fileBadge);
        meta.appendChild(lineBadge);

        const copyBtn = document.createElement('button');
        copyBtn.className = 'btn-copy-line';
        copyBtn.type = 'button';
        copyBtn.textContent = 'Copy Line';
        copyBtn.addEventListener('click', () => {
            navigator.clipboard.writeText(match.line).then(() => {
                copyBtn.textContent = 'Copied!';
                setTimeout(() => { copyBtn.textContent = 'Copy Line'; }, 1500);
            });
        });

        header.appendChild(meta);
        header.appendChild(copyBtn);

        const body = document.createElement('div');
        body.className = 'match-body';

        const pre = document.createElement('pre');
        pre.className = 'log-line';

        // Highlight matching QueryId while keeping the original string intact
        pre.innerHTML = highlightQueryId(match.line, QueryId);

        body.appendChild(pre);
        card.appendChild(header);
        card.appendChild(body);

        matchesContainer.appendChild(card);
    }

    function renderSkippedFile(skipped) {
        skippedPanel.classList.remove('hidden');
        const li = document.createElement('li');
        li.textContent = `${skipped.fileName}: ${skipped.reason}`;
        skippedList.appendChild(li);
    }

    function escapeHtml(text) {
        return text
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#039;');
    }

    function highlightQueryId(line, QueryId) {
        if (!QueryId) return escapeHtml(line);
        const escapedQueryId = escapeHtml(QueryId);
        const escapedLine = escapeHtml(line);
        
        // Exact case-sensitive match replacement
        return escapedLine.split(escapedQueryId).join(`<span class="QueryId-highlight">${escapedQueryId}</span>`);
    }

    // Copy All functionality: copies ONLY original raw lines
    btnCopyAll.addEventListener('click', () => {
        if (accumulatedMatches.length === 0) return;

        const allLines = accumulatedMatches.map(m => m.line).join('\n');
        navigator.clipboard.writeText(allLines).then(() => {
            copyAllText.textContent = 'Copied!';
            btnCopyAll.style.borderColor = 'var(--success)';
            setTimeout(() => {
                copyAllText.textContent = 'Copy All';
                btnCopyAll.style.borderColor = '';
            }, 2000);
        }).catch(err => {
            console.error('Failed to copy lines:', err);
            showAlert('Clipboard access denied.', 'warning');
        });
    });

    // Download Results functionality
    btnDownload.addEventListener('click', () => {
        if (accumulatedMatches.length === 0) return;

        const headerLines = [
            'Search Report - Structured Log Explorer',
            '==================================',
            `Folder: ${currentSearchQuery.folderPath}`,
            `QueryId: ${currentSearchQuery.QueryId}`,
            `Files Scanned: ${summaryScanned.textContent}`,
            `Files Skipped: ${skippedFiles.length}`,
            `Matching Lines: ${accumulatedMatches.length}`,
            `Execution Time: ${summaryTime.textContent}`,
            ''
        ];

        if (skippedFiles.length > 0) {
            headerLines.push('Skipped Files:');
            skippedFiles.forEach(s => headerLines.push(`  - ${s.fileName}: ${s.reason}`));
            headerLines.push('');
        }

        headerLines.push('---');
        headerLines.push('');

        const content = headerLines.join('\r\n') + accumulatedMatches.map(m => m.line).join('\r\n');
        const blob = new Blob([content], { type: 'text/plain;charset=utf-8' });
        const url = URL.createObjectURL(blob);
        
        const a = document.createElement('a');
        a.href = url;
        a.download = `LogSearchResults_${new Date().toISOString().replace(/[:.]/g, '-')}.txt`;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        URL.revokeObjectURL(url);
    });
});

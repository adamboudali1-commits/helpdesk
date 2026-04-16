(function () {
	const THEME_KEY = "supportsphere-theme";
	const themeToggle = document.getElementById("theme-toggle-inline");

	function applyTheme(theme) {
		document.documentElement.setAttribute("data-theme", theme);
	}

	function syncThemeToggle(theme) {
		if (themeToggle && themeToggle.type === "checkbox") {
			themeToggle.checked = theme === "dark";
		}
	}

	const savedTheme = localStorage.getItem(THEME_KEY) || "light";
	applyTheme(savedTheme);
	syncThemeToggle(savedTheme);

	function toggleTheme() {
		const current = document.documentElement.getAttribute("data-theme") || "light";
		const next = current === "light" ? "dark" : "light";
		localStorage.setItem(THEME_KEY, next);
		applyTheme(next);
		syncThemeToggle(next);
	}

	if (themeToggle) {
		if (themeToggle.type === "checkbox") {
			themeToggle.addEventListener("change", function () {
				const next = themeToggle.checked ? "dark" : "light";
				localStorage.setItem(THEME_KEY, next);
				applyTheme(next);
			});
		} else {
			themeToggle.addEventListener("click", toggleTheme);
		}
	}

	function initSupportSphereCharts() {
		if (!window.supportSphereCharts || window.__supportSphereChartsInitialized || typeof Chart === "undefined") {
			return;
		}

		const trendCanvas = document.getElementById("ticketsTrendChart");
		const categoryCanvas = document.getElementById("categoryChart");

		if (trendCanvas) {
			new Chart(trendCanvas, {
				type: "line",
				data: {
					labels: window.supportSphereCharts.trendLabels,
					datasets: [{
						label: window.supportSphereCharts.ticketsLabel || "Tickets",
						data: window.supportSphereCharts.trendValues,
						borderColor: "#0e7490",
						backgroundColor: "rgba(14, 116, 144, 0.18)",
						tension: 0.3,
						fill: true
					}]
				},
				options: {
					responsive: true,
					plugins: { legend: { display: false } }
				}
			});
		}

		if (categoryCanvas) {
			new Chart(categoryCanvas, {
				type: "doughnut",
				data: {
					labels: window.supportSphereCharts.categoryLabels,
					datasets: [{
						data: window.supportSphereCharts.categoryValues,
						backgroundColor: ["#0e7490", "#f59e0b", "#3b82f6", "#14b8a6", "#ef4444", "#8b5cf6"]
					}]
				},
				options: {
					responsive: true,
					plugins: { legend: { position: "bottom" } }
				}
			});
		}

		window.__supportSphereChartsInitialized = true;
	}

	function escapeHtml(value) {
		if (value === null || value === undefined) {
			return "";
		}

		return String(value)
			.replaceAll("&", "&amp;")
			.replaceAll("<", "&lt;")
			.replaceAll(">", "&gt;")
			.replaceAll('"', "&quot;")
			.replaceAll("'", "&#39;");
	}

	function setText(id, value) {
		const node = document.getElementById(id);
		if (!node) {
			return;
		}

		node.textContent = value;
	}

	function formatNumber(value, fractionDigits) {
		const safe = Number.isFinite(Number(value)) ? Number(value) : 0;
		return safe.toFixed(fractionDigits);
	}

	function formatPercent(value) {
		return `${formatNumber(value, 2)}%`;
	}

	function getStateLabel(state, i18n) {
		switch (state) {
			case "critical":
				return i18n.stateCritical || "Critical";
			case "warning":
				return i18n.stateWarning || "Warning";
			default:
				return i18n.stateOk || "OK";
		}
	}

	function setKpiState(chipId, state, i18n) {
		const chip = document.getElementById(chipId);
		if (!chip) {
			return;
		}

		chip.classList.remove("kpi-state-ok", "kpi-state-warning", "kpi-state-critical");
		chip.classList.add(`kpi-state-${state}`);
		chip.textContent = getStateLabel(state, i18n);
	}

	function upsertChart(canvasId, type, labels, values, visualOptions) {
		const canvas = document.getElementById(canvasId);
		if (!canvas || typeof Chart === "undefined") {
			return null;
		}

		if (!window.__supportSphereChartsRegistry) {
			window.__supportSphereChartsRegistry = {};
		}

		const existing = window.__supportSphereChartsRegistry[canvasId];
		if (existing) {
			existing.data.labels = labels;
			existing.data.datasets[0].data = values;
			existing.update();
			return existing;
		}

		const chart = new Chart(canvas, {
			type,
			data: {
				labels,
				datasets: [visualOptions.dataset]
			},
			options: visualOptions.options
		});

		window.__supportSphereChartsRegistry[canvasId] = chart;
		return chart;
	}

	function applyDashboardCharts(summary) {
		const trendLabels = (summary.ticketsPerDay || []).map((point) => point.label);
		const trendValues = (summary.ticketsPerDay || []).map((point) => Number(point.value || 0));
		const categoryLabels = (summary.categoriesDistribution || []).map((point) => point.label);
		const categoryValues = (summary.categoriesDistribution || []).map((point) => Number(point.value || 0));
		const sourceLabels = (summary.slaComplianceBySource || []).map((point) => point.label);
		const sourceValues = (summary.slaComplianceBySource || []).map((point) => Number(point.value || 0));
		const priorityLabels = (summary.slaBreachesByPriority || []).map((point) => point.label);
		const priorityValues = (summary.slaBreachesByPriority || []).map((point) => Number(point.value || 0));

		upsertChart("ticketsTrendChart", "line", trendLabels, trendValues, {
			dataset: {
				label: "Tickets",
				data: trendValues,
				borderColor: "#0e7490",
				backgroundColor: "rgba(14, 116, 144, 0.18)",
				tension: 0.3,
				fill: true
			},
			options: {
				responsive: true,
				plugins: { legend: { display: false } }
			}
		});

		upsertChart("categoryChart", "doughnut", categoryLabels, categoryValues, {
			dataset: {
				data: categoryValues,
				backgroundColor: ["#0e7490", "#f59e0b", "#3b82f6", "#14b8a6", "#ef4444", "#8b5cf6"]
			},
			options: {
				responsive: true,
				plugins: { legend: { position: "bottom" } }
			}
		});

		upsertChart("slaSourceChart", "bar", sourceLabels, sourceValues, {
			dataset: {
				label: "SLA %",
				data: sourceValues,
				backgroundColor: "rgba(14, 116, 144, 0.56)",
				borderColor: "#0e7490",
				borderWidth: 1
			},
			options: {
				responsive: true,
				plugins: { legend: { display: false } },
				scales: {
					y: {
						beginAtZero: true,
						max: 100
					}
				}
			}
		});

		upsertChart("breachPriorityChart", "bar", priorityLabels, priorityValues, {
			dataset: {
				label: "Breaches",
				data: priorityValues,
				backgroundColor: "rgba(190, 24, 93, 0.55)",
				borderColor: "#be185d",
				borderWidth: 1
			},
			options: {
				responsive: true,
				plugins: { legend: { display: false } },
				scales: {
					y: { beginAtZero: true }
				}
			}
		});
	}

	function getSeriesStats(points) {
		const safePoints = Array.isArray(points) ? points : [];
		const total = safePoints.length;
		const nonZero = safePoints.filter((point) => Number(point.value || 0) > 0).length;
		return { total, nonZero };
	}

	function setSyncBadgeText(id, label, stats, i18n) {
		setText(id, `${label}: ${stats.total} (${i18n.nonZeroPoints || "Non-zero"}: ${stats.nonZero})`);
	}

	function applyDashboardDataSync(summary, i18n) {
		const trendStats = getSeriesStats(summary.ticketsPerDay);
		const categoryStats = getSeriesStats(summary.categoriesDistribution);
		const channelStats = getSeriesStats(summary.slaComplianceBySource);
		const priorityStats = getSeriesStats(summary.slaBreachesByPriority);

		setSyncBadgeText("dashboardTrendPoints", i18n.trendPoints || "Trend points", trendStats, i18n);
		setSyncBadgeText("dashboardCategoryPoints", i18n.categorySegments || "Category segments", categoryStats, i18n);
		setSyncBadgeText("dashboardChannelPoints", i18n.channelSegments || "Channel segments", channelStats, i18n);
		setSyncBadgeText("dashboardPriorityPoints", i18n.prioritySegments || "Priority segments", priorityStats, i18n);

		const statusNode = document.getElementById("dashboardDataSyncStatus");
		if (!statusNode) {
			return;
		}

		const totalPoints = trendStats.total + categoryStats.total + channelStats.total + priorityStats.total;
		const nonZeroPoints = trendStats.nonZero + categoryStats.nonZero + channelStats.nonZero + priorityStats.nonZero;

		let statusText = i18n.noData || "No data";
		let badgeClass = "text-bg-warning";

		if (totalPoints > 0 && nonZeroPoints > 0) {
			statusText = i18n.dataReady || "Data ready";
			badgeClass = "text-bg-success";
		} else if (totalPoints > 0) {
			statusText = i18n.allValuesZero || "All values are zero";
			badgeClass = "text-bg-secondary";
		}

		statusNode.classList.remove("text-bg-light", "text-bg-success", "text-bg-warning", "text-bg-secondary");
		statusNode.classList.add(badgeClass);
		statusNode.textContent = `${i18n.dataSyncStatus || "Data sync status"}: ${statusText}`;
	}

	function applyDashboardKpis(summary, i18n) {
		const openTickets = Number(summary.openTickets ?? 0);
		const pendingTickets = Number(summary.pendingTickets ?? 0);
		const breaches = Number(summary.slaBreaches ?? 0);
		const risk = Number(summary.ticketsAtRiskNextTwoHours ?? 0);
		const slaCompliance = Number(summary.slaComplianceRate ?? 0);
		const firstResponseSla = Number(summary.firstResponseSlaRate ?? 0);
		const resolutionSla = Number(summary.resolutionSlaRate ?? 0);
		const mttr = Number(summary.meanTimeToResolutionMinutes ?? 0);
		const fcr = Number(summary.firstContactResolutionRate ?? 0);
		const csat = Number(summary.csatScore ?? 0);
		const activeAgents = Number(summary.activeAgents ?? 0);
		const availableAgents = Number(summary.availableAgents ?? 0);

		setText("kpi-open", summary.openTickets ?? 0);
		setText("kpi-pending", summary.pendingTickets ?? 0);
		setText("kpi-sla-breach", summary.slaBreaches ?? 0);
		setText("kpi-sla-risk", summary.ticketsAtRiskNextTwoHours ?? 0);
		setText("kpi-sla-compliance", formatPercent(summary.slaComplianceRate ?? 0));
		setText("kpi-first-response-sla", formatPercent(summary.firstResponseSlaRate ?? 0));
		setText("kpi-resolution-sla", formatPercent(summary.resolutionSlaRate ?? 0));
		setText("kpi-mttr", formatNumber(summary.meanTimeToResolutionMinutes ?? 0, 2));
		setText("kpi-fcr", formatPercent(summary.firstContactResolutionRate ?? 0));
		setText("kpi-csat", `${formatNumber(summary.csatScore ?? 0, 2)} / 5`);
		setText("kpi-csat-meta", `${formatPercent(summary.csatPositiveRate ?? 0)} (${summary.csatResponses ?? 0})`);
		setText("kpi-active-agents", summary.activeAgents ?? 0);
		setText("kpi-available-agents", summary.availableAgents ?? 0);
		setText("kpi-busy-agents", `${i18n.busy}: ${summary.busyAgents ?? 0}`);
		setText("kpi-escalations", summary.escalationAlertsCount ?? 0);

		setKpiState("kpi-open-state", openTickets > 80 ? "critical" : openTickets > 40 ? "warning" : "ok", i18n);
		setKpiState("kpi-pending-state", pendingTickets > 60 ? "critical" : pendingTickets > 30 ? "warning" : "ok", i18n);
		setKpiState("kpi-sla-breach-state", breaches > 0 ? "critical" : "ok", i18n);
		setKpiState("kpi-sla-risk-state", risk > 10 ? "critical" : risk > 0 ? "warning" : "ok", i18n);
		setKpiState("kpi-sla-compliance-state", slaCompliance < 90 ? "critical" : slaCompliance < 95 ? "warning" : "ok", i18n);
		setKpiState("kpi-first-response-sla-state", firstResponseSla < 90 ? "critical" : firstResponseSla < 95 ? "warning" : "ok", i18n);
		setKpiState("kpi-resolution-sla-state", resolutionSla < 90 ? "critical" : resolutionSla < 95 ? "warning" : "ok", i18n);
		setKpiState("kpi-mttr-state", mttr > 480 ? "critical" : mttr > 240 ? "warning" : "ok", i18n);
		setKpiState("kpi-fcr-state", fcr < 60 ? "critical" : fcr < 75 ? "warning" : "ok", i18n);
		setKpiState("kpi-csat-state", csat < 3.8 ? "critical" : csat < 4.3 ? "warning" : "ok", i18n);
		setKpiState("kpi-active-agents-state", activeAgents <= 0 ? "critical" : activeAgents <= 2 ? "warning" : "ok", i18n);
		setKpiState("kpi-available-agents-state", availableAgents <= 0 ? "critical" : availableAgents <= 1 ? "warning" : "ok", i18n);
	}

	function clampUtilization(value) {
		const parsed = Number(value);
		if (!Number.isFinite(parsed)) {
			return 0;
		}

		return Math.max(0, Math.min(100, parsed));
	}

	function getWorkloadStatus(agent) {
		const label = agent.availabilityStatus || "Disponible";
		let badgeClass = "bg-emerald-100 text-emerald-700 ring-1 ring-emerald-200";
		let progressClass = "bg-emerald-500";

		if (label.toLowerCase().includes("modéré") || label.toLowerCase().includes("modere")) {
			badgeClass = "bg-amber-100 text-amber-700 ring-1 ring-amber-200";
			progressClass = "bg-amber-500";
		} else if (label.toLowerCase().includes("chargé") || label.toLowerCase().includes("charge")) {
			badgeClass = "bg-orange-100 text-orange-700 ring-1 ring-orange-200";
			progressClass = "bg-orange-500";
		}

		return {
			label: label,
			badgeClass: badgeClass,
			progressClass: progressClass
		};
	}

	function resolveAgentPerformanceRating(agent) {
		// Extension hook: custom providers can still override performance rating if needed.
		const provider = window.supportSpherePerformanceProvider;
		if (provider && typeof provider.getRating === "function") {
			const rating = Number(provider.getRating(agent));
			if (Number.isFinite(rating)) {
				return Math.max(1, Math.min(5, rating));
			}
		}

		// Fallback deterministic score in [3..5] for agents with no collected feedback yet.
		const seedSource = `${agent.agentId || ""}-${agent.agentName || ""}`;
		const seed = Array.from(seedSource).reduce((acc, char) => acc + char.charCodeAt(0), 0);
		return 3 + (seed % 3);
	}

	function applyAgentAvailability(summary, i18n) {
		const container = document.getElementById("agentAvailabilityReactRoot");
		if (!container) {
			return;
		}

		const rows = summary.agentAvailability || [];
		if (rows.length === 0) {
			container.innerHTML = `<div class="rounded-2xl border border-slate-200 bg-slate-50 px-4 py-6 text-sm text-slate-600">${escapeHtml(i18n.noAgents || i18n.noEscalations)}</div>`;
			return;
		}

		if (typeof window.React === "undefined" || typeof window.ReactDOM === "undefined" || typeof window.ReactDOM.createRoot !== "function") {
			container.innerHTML = `<div class="rounded-2xl border border-slate-200 bg-slate-50 px-4 py-6 text-sm text-slate-600">React.js is not loaded yet.</div>`;
			return;
		}

		const React = window.React;
		const createElement = React.createElement;

		if (!container.__supportSphereReactRoot) {
			container.__supportSphereReactRoot = window.ReactDOM.createRoot(container);
		}

		const normalizedRows = rows.map((agent) => {
			const utilizationRate = clampUtilization(agent.utilizationRate);
			const feedbackCount = Number(agent.performanceFeedbackCount || 0);
			const backendRating = Number(agent.performanceRating || 0);
			const hasRealFeedback = feedbackCount > 0 && Number.isFinite(backendRating) && backendRating > 0;
			const effectiveRating = hasRealFeedback
				? Math.max(1, Math.min(5, backendRating))
				: resolveAgentPerformanceRating(agent);
			const performanceStars = Math.max(1, Math.min(5, Math.round(effectiveRating)));

			return {
				agentId: agent.agentId,
				agentName: agent.agentName || "Agent technique",
				activeTickets: Number(agent.activeTickets || 0),
				utilizationRate,
				status: getWorkloadStatus(agent),
				performanceRating: effectiveRating,
				performanceStars,
				performanceFeedbackCount: feedbackCount,
				hasRealFeedback
			};
		});

		const tableHeader = [
			{ key: "Agent technique", label: "Agent technique", iconClass: "bi bi-person-circle" },
			{ key: "tickets", label: "Tickets actifs", iconClass: "bi bi-ticket-detailed" },
			{ key: "workload", label: "Charge (%)", iconClass: "bi bi-bar-chart-line" },
			{ key: "status", label: "Statut", iconClass: "bi bi-traffic-light" },
			{ key: "performance", label: "Performance", iconClass: "bi bi-lightning-charge-fill" }
		];

		const headerRow = createElement(
			"tr",
			{ key: "header-row" },
			tableHeader.map((header) => createElement("th", {
				key: header.key,
				className: "px-4 py-3 text-left text-xs font-semibold uppercase tracking-wide"
			}, createElement("span", {
				className: "inline-flex items-center gap-2"
			}, [
				createElement("i", { key: `${header.key}-icon`, className: header.iconClass }),
				createElement("span", { key: `${header.key}-label` }, header.label)
			])))
		);

		const bodyRows = normalizedRows.map((agent) => createElement("tr", {
			key: agent.agentId || agent.agentName,
			className: "transition-all duration-200 hover:bg-cyan-50/40"
		}, [
			createElement("td", {
				key: "Agent technique",
				className: "px-4 py-3 font-medium text-slate-900"
			}, agent.agentName),
			createElement("td", {
				key: "tickets",
				className: "px-4 py-3 text-slate-700"
			}, String(agent.activeTickets)),
			createElement("td", {
				key: "workload",
				className: "px-4 py-3"
			}, createElement("div", {
				className: "min-w-[210px]"
			}, [
				createElement("div", {
					key: "meta",
					className: "mb-1 flex items-center justify-between text-xs text-slate-500"
				}, [
					createElement("span", { key: "label" }, "Workload"),
					createElement("span", {
						key: "value",
						className: "font-semibold text-slate-700"
					}, `${formatNumber(agent.utilizationRate, 2)}%`)
				]),
				createElement("div", {
					key: "track",
					className: "h-2.5 w-full overflow-hidden rounded-full bg-slate-200"
				}, createElement("div", {
					className: `h-full ${agent.status.progressClass} transition-all duration-700 ease-out`,
					style: { width: `${agent.utilizationRate}%` }
				}))
			])),
			createElement("td", {
				key: "status",
				className: "px-4 py-3"
			}, createElement("span", {
				className: `inline-flex items-center rounded-full px-2.5 py-1 text-xs font-semibold ${agent.status.badgeClass}`
			}, agent.status.label)),
			createElement("td", {
				key: "performance",
				className: "px-4 py-3"
			}, createElement("div", {
				className: "inline-flex items-center gap-2"
			}, [
				createElement("div", {
					key: "stars",
					className: "inline-flex items-center gap-0.5 text-base leading-none"
				}, Array.from({ length: 5 }, (_, index) => createElement("span", {
					key: index,
					className: index < agent.performanceStars ? "text-amber-400" : "text-slate-300"
				}, "★"))),
				createElement("span", {
					key: "score",
					className: "text-xs font-medium text-slate-500"
				}, `${formatNumber(agent.performanceRating, 2)}/5`),
				agent.hasRealFeedback
					? createElement("span", {
						key: "feedback-count",
						className: "text-[11px] text-slate-400"
					}, `(${agent.performanceFeedbackCount})`)
					: createElement("span", {
						key: "feedback-count",
						className: "text-[10px] bg-slate-100/50 text-slate-400 border border-slate-200 px-1.5 py-0.5 rounded-md ml-1 font-medium select-none tracking-wide uppercase"
					}, "Attente")
			]))
		]));

		const tableWrap = createElement(
			"div",
			{
				key: "table-wrap",
				className: "overflow-x-auto rounded-2xl border border-slate-200 bg-white shadow-sm"
			},
			createElement("table", {
				className: "min-w-full table-auto text-sm"
			}, [
				createElement("thead", {
					key: "thead",
					className: "bg-slate-50 text-slate-700"
				}, headerRow),
				createElement("tbody", {
					key: "tbody",
					className: "divide-y divide-slate-100"
				}, bodyRows)
			])
		);

		container.__supportSphereReactRoot.render(tableWrap);
	}

	function formatTemplate(template, value) {
		if (!template) {
			return String(value);
		}

		return template.replace("{0}", String(value));
	}

	function applyEscalationAlerts(summary, i18n) {
		const container = document.getElementById("escalationAlertsReactRoot");
		if (!container) {
			return;
		}

		if (!container.__supportSphereEscalationReactRoot) {
			const React = window.React;
			const ReactDOMContext = window.ReactDOM;

			if (!React || !ReactDOMContext) {
				return;
			}

			container.__supportSphereEscalationReactRoot = ReactDOMContext.createRoot(container);
		}

		const alerts = Array.isArray(summary.escalationAlerts) ? summary.escalationAlerts : [];
		const React = window.React;
		const createElement = React.createElement;

		const header = createElement("div", {
			key: "escalation-header",
			className: "flex items-center justify-between mb-4 px-2"
		}, [
			createElement("div", {
				key: "title-wrap",
				className: "flex items-center gap-2"
			}, [
				createElement("i", {
					key: "icon",
					className: "bi bi-bell-fill text-rose-500 text-xl"
				}),
				createElement("h5", {
					key: "title",
					className: "m-0 font-semibold text-slate-800"
				}, "Alertes d'escalade"),
				createElement("span", {
					key: "badge",
					className: "ml-2 inline-flex items-center rounded-full bg-rose-100 px-2.5 py-0.5 text-xs font-semibold text-rose-700"
				}, alerts.length)
			])
		]);

		let bodyContent;

		if (alerts.length === 0) {
			bodyContent = createElement("div", {
				key: "empty-state",
				className: "flex flex-col items-center justify-center rounded-2xl border border-dashed border-slate-300 bg-slate-50 p-8 text-center"
			}, [
				createElement("i", {
					key: "icon",
					className: "bi bi-check-circle text-4xl text-emerald-400 mb-3"
				}),
				createElement("h3", {
					key: "title",
					className: "text-sm font-medium text-slate-900"
				}, i18n.noEscalations || "Aucune alerte d'escalade"),
				createElement("p", {
					key: "sub",
					className: "mt-1 text-sm text-slate-500"
				}, "Tous les tickets sont actuellement dans les temps.")
			]);
		} else {
			const alertCards = alerts.map((alert) => {
				const isBreached = alert.isBreached || alert.minutesToDeadline < 0;
				const minutes = Math.abs(alert.minutesToDeadline || 0);

				const statusText = isBreached
					? formatTemplate(i18n.overdueBy || "En retard de {0} min", minutes)
					: formatTemplate(i18n.dueIn || "�ch�ance dans {0} min", minutes);

				const statusColorClass = isBreached ? "text-rose-600 bg-rose-50 border-rose-200" : "text-amber-600 bg-amber-50 border-amber-200";
				const iconClass = isBreached ? "bi bi-exclamation-triangle text-rose-500" : "bi bi-clock-history text-amber-500";

				return createElement("a", {
					key: alert.ticketId,
					href: `/Tickets/Details/${alert.ticketId}`,
					className: "group relative flex flex-col gap-3 rounded-xl border border-slate-200 bg-white p-4 shadow-sm transition-all hover:border-slate-300 hover:shadow-md sm:flex-row sm:items-center sm:justify-between no-underline"
				}, [
					// Left side: Ticket info
					createElement("div", {
						key: "info",
						className: "flex items-start gap-4"
					}, [
						createElement("div", {
							key: "icon-wrap",
							className: "mt-1 flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-slate-50"
						}, createElement("i", { className: iconClass })),
						createElement("div", {
							key: "details"
						}, [
							createElement("h6", {
								key: "ticket-title",
								className: "m-0 font-semibold text-slate-900 group-hover:text-cyan-700 transition-colors"
							}, `${alert.ticketNumber} - ${alert.title || "Ticket"}`),
							createElement("div", {
								key: "meta",
								className: "mt-1 flex flex-wrap items-center gap-2 text-xs text-slate-500"
							}, [
								createElement("span", {
									key: "priority",
									className: "inline-flex items-center gap-1 rounded bg-slate-100 px-1.5 py-0.5 font-medium text-slate-700"
								}, String(alert.priority || "")),
								createElement("span", { key: "dot1" }, "�"),
								createElement("span", { key: "status" }, String(alert.status || "")),
								createElement("span", { key: "dot2" }, "�"),
								createElement("span", { key: "Utilisateur" }, createElement("span", { className: "text-slate-400" }, "De: "), alert.customerName || "Inconnu"),
								createElement("span", { key: "dot3" }, "�"),
								createElement("span", { key: "Agent technique" }, createElement("span", { className: "text-slate-400" }, "agent: "), alert.assignedAgentName || i18n.unassigned || "Non assign�")
							])
						])
					]),
					// Right side: Time status
					createElement("div", {
						key: "time-status",
						className: `inline-flex shrink-0 items-center whitespace-nowrap rounded-lg border px-3 py-1.5 font-semibold text-sm ${statusColorClass}`
					}, statusText)
				]);
			});

			bodyContent = createElement("div", {
				key: "alert-grid",
				className: "grid grid-cols-1 md:grid-cols-2 gap-3"
			}, alertCards);
		}

		container.__supportSphereEscalationReactRoot.render(createElement("div", {
			className: "w-full"
		}, [header, bodyContent]));
	}

	function applyLastRefresh(refreshedAtUtc, i18n) {
		const label = document.getElementById("dashboardLastRefresh");
		if (!label) {
			return;
		}

		const parsedDate = refreshedAtUtc ? new Date(refreshedAtUtc) : new Date();
		const text = `${i18n.lastRefresh}: ${parsedDate.toLocaleString()}`;
		label.textContent = text;
	}

	function applyDashboardPayload(payload, runtime) {
		if (!payload || !payload.summary) {
			return;
		}

		const summary = payload.summary;
		applyDashboardKpis(summary, runtime.i18n || {});
		applyDashboardCharts(summary);
		applyDashboardDataSync(summary, runtime.i18n || {});
		applyAgentAvailability(summary, runtime.i18n || {});
		applyEscalationAlerts(summary, runtime.i18n || {});
		applyLastRefresh(payload.refreshedAtUtc, runtime.i18n || {});
	}

	function buildUrlWithParams(baseUrl, params) {
		if (!baseUrl) {
			return "";
		}

		const url = new URL(baseUrl, window.location.origin);
		Object.keys(params || {}).forEach((key) => {
			const value = params[key];
			if (value !== undefined && value !== null && value !== "") {
				url.searchParams.set(key, String(value));
			}
		});

		return `${url.pathname}${url.search}`;
	}

	function setDrilldownExportLinks(metricId, runtime) {
		const excelBtn = document.getElementById("kpiExportExcelBtn");
		const pdfBtn = document.getElementById("kpiExportPdfBtn");

		if (!excelBtn || !pdfBtn) {
			return;
		}

		if (!metricId || !runtime.drilldownExportUrl) {
			excelBtn.href = "#";
			pdfBtn.href = "#";
			excelBtn.classList.add("disabled");
			pdfBtn.classList.add("disabled");
			return;
		}

		excelBtn.href = buildUrlWithParams(runtime.drilldownExportUrl, { metricId, format: "excel" });
		pdfBtn.href = buildUrlWithParams(runtime.drilldownExportUrl, { metricId, format: "pdf" });
		excelBtn.classList.remove("disabled");
		pdfBtn.classList.remove("disabled");
	}

	function formatDrilldownMetric(metricId, value) {
		if (metricId === "mttr") {
			return `${formatNumber(value, 2)} min`;
		}

		if (metricId === "csat") {
			return `${formatNumber(value, 2)} / 5`;
		}

		return formatPercent(value);
	}

	function renderDrilldownRows(metricId, rows, i18n) {
		const body = document.getElementById("kpiDrilldownBody");
		if (!body) {
			return;
		}

		if (!rows || rows.length === 0) {
			body.innerHTML = `<tr><td colspan="6">${escapeHtml(i18n.noRows)}</td></tr>`;
			return;
		}

		body.innerHTML = rows.map((row) => {
			return `<tr>
				<td>${escapeHtml(row.dimension)}</td>
				<td>${escapeHtml(row.segment)}</td>
				<td>${escapeHtml(formatDrilldownMetric(metricId, row.metricValue))}</td>
				<td>${escapeHtml(row.ticketCount)}</td>
				<td>${escapeHtml(formatPercent(row.sharePercent))}</td>
				<td>${escapeHtml(row.insight)}</td>
			</tr>`;
		}).join("");
	}

	async function openKpiDrilldown(metricId, runtime) {
		const title = document.getElementById("kpiDrilldownTitle");
		const summary = document.getElementById("kpiDrilldownSummary");
		const body = document.getElementById("kpiDrilldownBody");
		const modalElement = document.getElementById("kpiDrilldownModal");

		if (!title || !summary || !body || !modalElement || typeof bootstrap === "undefined") {
			return;
		}

		title.textContent = "KPI Drilldown";
		summary.textContent = runtime.i18n.loading;
		body.innerHTML = `<tr><td colspan="6">${escapeHtml(runtime.i18n.loading)}</td></tr>`;

		const modal = bootstrap.Modal.getOrCreateInstance(modalElement);
		modal.show();
		setDrilldownExportLinks(metricId, runtime);

		const drilldownUrl = buildUrlWithParams(runtime.drilldownUrl, { metricId });
		if (!drilldownUrl) {
			summary.textContent = "Drilldown URL is not configured.";
			return;
		}

		try {
			const response = await fetch(drilldownUrl, {
				headers: { "X-Requested-With": "XMLHttpRequest" },
				cache: "no-store"
			});

			if (!response.ok) {
				summary.textContent = `Drilldown request failed (${response.status}).`;
				return;
			}

			const payload = await response.json();
			title.textContent = payload.title || "KPI Drilldown";
			summary.textContent = payload.summary || "";
			renderDrilldownRows(payload.metricId || metricId, payload.rows || [], runtime.i18n || {});
		} catch (error) {
			summary.textContent = "Unable to load drilldown details.";
			console.warn("Drilldown request failed", error);
		}
	}

	function wireKpiDrilldown(runtime) {
		document.querySelectorAll(".kpi-drilldown-trigger[data-metric]").forEach((card) => {
			const metricId = card.getAttribute("data-metric");
			if (!metricId) {
				return;
			}

			card.addEventListener("click", () => openKpiDrilldown(metricId, runtime));
			card.addEventListener("keydown", (event) => {
				if (event.key === "Enter" || event.key === " ") {
					event.preventDefault();
					openKpiDrilldown(metricId, runtime);
				}
			});
		});
	}

	async function refreshDashboardPayload(runtime) {
		if (!runtime || !runtime.refreshUrl) {
			return;
		}

		try {
			const response = await fetch(runtime.refreshUrl, {
				headers: { "X-Requested-With": "XMLHttpRequest" },
				cache: "no-store"
			});

			if (!response.ok) {
				return;
			}

			const payload = await response.json();
			applyDashboardPayload(payload, runtime);
		} catch (error) {
			console.warn("Dashboard refresh failed", error);
		}
	}

	function initSupportSphereDashboardRuntime() {
		if (!window.supportSphereDashboardRuntime || window.__supportSphereDashboardInitialized) {
			return;
		}

		const runtime = window.supportSphereDashboardRuntime;
		applyDashboardPayload(runtime.initialPayload, runtime);
		wireKpiDrilldown(runtime);

		const manualRefreshBtn = document.getElementById("dashboardManualRefreshBtn");
		if (manualRefreshBtn) {
			manualRefreshBtn.addEventListener("click", () => refreshDashboardPayload(runtime));
		}

		const intervalMs = Number(runtime.refreshIntervalMs || 60000);
		if (intervalMs > 0 && !window.__supportSphereDashboardRefreshTimerId) {
			window.__supportSphereDashboardRefreshTimerId = setInterval(() => refreshDashboardPayload(runtime), intervalMs);
		}

		window.__supportSphereDashboardInitialized = true;
	}

	function initSupportSphereReports() {
		if (!window.supportSphereReports || window.__supportSphereReportsInitialized || typeof Chart === "undefined") {
			return;
		}

		const reportsCanvas = document.getElementById("reportsTrendChart");
		const reportsSourceCanvas = document.getElementById("reportsSlaSourceChart");
		const reportsBreachCanvas = document.getElementById("reportsBreachPriorityChart");
		if (reportsCanvas) {
			new Chart(reportsCanvas, {
				type: "bar",
				data: {
					labels: window.supportSphereReports.labels,
					datasets: [{
						label: window.supportSphereReports.ticketsLabel || "Tickets",
						data: window.supportSphereReports.values,
						backgroundColor: "rgba(14, 116, 144, 0.55)",
						borderColor: "#0e7490",
						borderWidth: 1
					}]
				},
				options: {
					responsive: true,
					plugins: { legend: { display: false } }
				}
			});
		}

		if (reportsSourceCanvas) {
			new Chart(reportsSourceCanvas, {
				type: "bar",
				data: {
					labels: window.supportSphereReports.sourceLabels || [],
					datasets: [{
						label: "SLA %",
						data: window.supportSphereReports.sourceValues || [],
						backgroundColor: "rgba(14, 116, 144, 0.55)",
						borderColor: "#0e7490",
						borderWidth: 1
					}]
				},
				options: {
					responsive: true,
					plugins: { legend: { display: false } },
					scales: {
						y: {
							beginAtZero: true,
							max: 100
						}
					}
				}
			});
		}

		if (reportsBreachCanvas) {
			new Chart(reportsBreachCanvas, {
				type: "bar",
				data: {
					labels: window.supportSphereReports.breachLabels || [],
					datasets: [{
						label: "Breaches",
						data: window.supportSphereReports.breachValues || [],
						backgroundColor: "rgba(190, 24, 93, 0.55)",
						borderColor: "#be185d",
						borderWidth: 1
					}]
				},
				options: {
					responsive: true,
					plugins: { legend: { display: false } },
					scales: {
						y: {
							beginAtZero: true
						}
					}
				}
			});
		}

		window.__supportSphereReportsInitialized = true;
	}

	function bootSupportSphereRuntime() {
		initSupportSphereCharts();
		initSupportSphereDashboardRuntime();
		initSupportSphereReports();
	}

	bootSupportSphereRuntime();

	if (document.readyState === "loading") {
		document.addEventListener("DOMContentLoaded", bootSupportSphereRuntime, { once: true });
	} else {
		setTimeout(bootSupportSphereRuntime, 0);
	}

	window.addEventListener("load", bootSupportSphereRuntime, { once: true });
})();

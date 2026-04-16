$path = "src/SupportSphere.Web/Views/Tickets/Details.cshtml"
$content = [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8)

$startStr = "                @if (Model.CanSubmitCsat)"
$endStr = "                @if (canManage)"

$start = $content.IndexOf($startStr)
$end = $content.IndexOf($endStr)

if ($start -ge 0 -and $end -gt $start) {
    $newBlock = @"
                @if (Model.CanSubmitCsat)
                {
                    <div class="ticket-card sidebar-card">
                        <div class="ticket-section-head">
                            <h6><i class="bi bi-star-fill text-warning"></i>@L["Évaluation de l'agent"]</h6>
                        </div>
                        <p class="small text-body-secondary mb-3">@L["Évaluez l'agent technique qui a traité votre ticket (obligatoire)."]</p>
                        <form asp-action="SubmitCsat" method="post" class="stack-form">
                            @Html.AntiForgeryToken()
                            <input type="hidden" name="id" value="@Model.Ticket.Id" />

                            <label class="form-label d-block text-center fs-5 mb-0">@L["Note"]</label>
                            <div class="star-rating d-flex flex-row-reverse justify-content-center mb-3">
                                <input type="radio" id="star5" name="score" value="5" @(Model.CurrentCsatScore == 5 ? "checked" : "") class="d-none" required />
                                <label for="star5" title="@L["5 étoiles"]" class="bi bi-star px-1 fs-3 text-warning cursor-pointer"></label>
                                
                                <input type="radio" id="star4" name="score" value="4" @(Model.CurrentCsatScore == 4 ? "checked" : "") class="d-none" />
                                <label for="star4" title="@L["4 étoiles"]" class="bi bi-star px-1 fs-3 text-warning cursor-pointer"></label>
                                
                                <input type="radio" id="star3" name="score" value="3" @(Model.CurrentCsatScore == 3 ? "checked" : "") class="d-none" />
                                <label for="star3" title="@L["3 étoiles"]" class="bi bi-star px-1 fs-3 text-warning cursor-pointer"></label>
                                
                                <input type="radio" id="star2" name="score" value="2" @(Model.CurrentCsatScore == 2 ? "checked" : "") class="d-none" />
                                <label for="star2" title="@L["2 étoiles"]" class="bi bi-star px-1 fs-3 text-warning cursor-pointer"></label>
                                
                                <input type="radio" id="star1" name="score" value="1" @(Model.CurrentCsatScore == 1 ? "checked" : "") class="d-none" />
                                <label for="star1" title="@L["1 étoile"]" class="bi bi-star px-1 fs-3 text-warning cursor-pointer"></label>
                            </div>

                            <style>
                            .star-rating input[type="radio"]:checked ~ label::before { content: "\F586" !important; }
                            .star-rating label:hover::before, .star-rating label:hover ~ label::before { content: "\F586" !important; }
                            </style>

                            <label class="form-label mb-1" for="csatComment">@L["Commentaire optionnel"]</label>
                            <textarea id="csatComment" name="comment" rows="3" class="form-control" placeholder="@L["Dites-nous ce que nous pouvons améliorer..."]">@Model.CurrentCsatComment</textarea>

                            <button class="btn btn-outline-primary mt-2" type="submit">
                                <i class="bi bi-check2-circle"></i>@(Model.CurrentCsatScore.HasValue ? L["Mettre à jour l'évaluation"] : L["Soumettre l'évaluation"])
                            </button>
                        </form>
                    </div>
                }

"@
    $newBlock += "`r`n"
    $finalContent = $content.Substring(0, $start) + $newBlock + $content.Substring($end)

    # Let's replace the English words for agents as well
    $finalContent = $finalContent.Replace('<h6><i class="bi bi-arrow-repeat"></i>@L["Update Status"]</h6>', '<h6><i class="bi bi-arrow-repeat"></i>@L["Mettre à jour le statut"]</h6>')
    $finalContent = $finalContent.Replace('<button class="btn btn-outline-primary" type="submit">@L["Apply"]</button>', '<button class="btn btn-outline-primary" type="submit">@L["Appliquer"]</button>')
    $finalContent = $finalContent.Replace('<h6><i class="bi bi-diagram-3"></i>@L["Update Category"]</h6>', '<h6><i class="bi bi-diagram-3"></i>@L["Mettre à jour la catégorie"]</h6>')
    $finalContent = $finalContent.Replace('<h6><i class="bi bi-arrow-up-circle"></i>@L["Update Priority"]</h6>', '<h6><i class="bi bi-arrow-up-circle"></i>@L["Mettre à jour la priorité"]</h6>')
    $finalContent = $finalContent.Replace('<h6><i class="bi bi-person-plus"></i>@L["Assign agent"]</h6>', '<h6><i class="bi bi-person-plus"></i>@L["Assigner un agent"]</h6>')
    $finalContent = $finalContent.Replace('<button class="btn btn-outline-primary" type="submit">@L["Assign"]</button>', '<button class="btn btn-outline-primary" type="submit">@L["Assigner"]</button>')

    [IO.File]::WriteAllText($path, $finalContent, [Text.Encoding]::UTF8)
    Write-Host "Success"
} else {
    Write-Host "Failed to find boundaries"
}
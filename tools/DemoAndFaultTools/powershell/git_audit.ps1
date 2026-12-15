<# git_audit.ps1 — TC-AUDIT-001: lịch sử commit theo thành viên. Dùng: .\git_audit.ps1 -Repo C:\repo #>
param([Parameter(Mandatory)][string]$Repo)
git -C $Repo shortlog -sne --all
git -C $Repo log --all --pretty=format:"%h %an <%ae> %ad %s" --date=iso | Select-Object -First 50
"HEAD: $(git -C $Repo rev-parse HEAD)"

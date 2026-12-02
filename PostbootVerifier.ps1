#requires -Version 5.1
Set-StrictMode -Version 2.0
$ErrorActionPreference='Stop'

function Get-VerificationResult([bool]$Present,[Nullable[int]]$Problem,[string]$ExpectedHash,[string]$ActualHash,[string]$Version){
    if(-not $Present){
        return [pscustomobject]@{Title='Driver verification needs attention';Detail='The selected AMD GPU was not found after the restart.'}
    }
    if($null -eq $Problem){
        return [pscustomobject]@{Title='Could not verify the driver';Detail='Windows did not provide the GPU device problem code.'}
    }
    if($Problem -ne 0){
        return [pscustomobject]@{Title='Driver verification needs attention';Detail="Windows reports device problem code $Problem for the selected AMD GPU."}
    }
    if([string]::IsNullOrWhiteSpace($ActualHash)){
        return [pscustomobject]@{Title='Could not verify the driver';Detail='The active driver INF could not be identified.'}
    }
    if($ActualHash -ne $ExpectedHash){
        return [pscustomobject]@{Title='Driver verification needs attention';Detail="The selected GPU is using a different driver than expected. Active version: $Version."}
    }
    return [pscustomobject]@{
        Title='Graphics driver verified'
        Detail="The selected GPU has no Windows device problem and is using the expected driver INF. Active version: $Version.`r`n`r`nThis does not verify AMD Software or every driver function."
    }
}

if($MyInvocation.InvocationName -eq '.'){return}
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$mutex=New-Object System.Threading.Mutex($false,'Local\AMDHandheldDriverInstallerVerification')
if(-not $mutex.WaitOne(0)){$mutex.Dispose();return}
try{
    $scriptPath=$PSCommandPath
    $statePath=[IO.Path]::ChangeExtension($scriptPath,'.json')
    $runKey='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    $runName='AMDHandheldDriverInstallerVerification'
    $startupError=$null
    try{
        $state=Get-Content -LiteralPath $statePath -Raw -ErrorAction Stop|ConvertFrom-Json -ErrorAction Stop
        if([string]$state.DeviceInstanceId -notmatch '^PCI\\VEN_1002&DEV_[0-9A-F]{4}&' -or
            [string]$state.ExpectedInfSha256 -notmatch '^[0-9A-F]{64}$'){
            throw 'The saved verification details are invalid.'
        }
        $previousBoot=[DateTime]::Parse([string]$state.BootTimeUtc,[Globalization.CultureInfo]::InvariantCulture,[Globalization.DateTimeStyles]::RoundtripKind).ToUniversalTime()
        $currentBoot=(Get-CimInstance Win32_OperatingSystem -ErrorAction Stop).LastBootUpTime.ToUniversalTime()
        if($previousBoot -eq $currentBoot){return}
    }catch{$startupError=$_.Exception.Message}

    $form=New-Object System.Windows.Forms.Form
    $form.Text='AMD driver verification'
    $form.StartPosition='CenterScreen'
    $form.ClientSize=New-Object System.Drawing.Size(560,230)
    $form.FormBorderStyle='FixedDialog'
    $form.MaximizeBox=$false
    $form.MinimizeBox=$false
    $form.BackColor=[Drawing.Color]::FromArgb(30,30,39)
    $form.ForeColor=[Drawing.Color]::FromArgb(235,235,242)
    $form.Font=New-Object System.Drawing.Font('Segoe UI',10)
    $heading=New-Object System.Windows.Forms.Label
    $heading.Text='Checking your graphics driver...'
    $heading.Font=New-Object System.Drawing.Font('Segoe UI Semibold',15)
    $heading.SetBounds(20,18,520,36)
    $form.Controls.Add($heading)
    $detail=New-Object System.Windows.Forms.Label
    $detail.Text='Checking the selected GPU and its active driver after the restart. This may take a little while.'
    $detail.SetBounds(20,65,520,100)
    $form.Controls.Add($detail)
    $close=New-Object System.Windows.Forms.Button
    $close.Text='Close'
    $close.SetBounds(410,180,130,32)
    $close.Enabled=$false
    $close.Add_Click({$form.Close()})
    $form.Controls.Add($close)
    $form.Add_FormClosing({param($sender,$eventArgs) if(-not $close.Enabled){$eventArgs.Cancel=$true}})
    $form.Add_Shown({
        $form.Refresh()
        try{
            if($startupError){throw $startupError}
            for($attempt=0;$attempt -lt 15;$attempt++){
                try{
                    $device=@(Get-PnpDevice -PresentOnly -Class Display -ErrorAction Stop|Where-Object{$_.InstanceId -eq [string]$state.DeviceInstanceId})
                    if($device.Count -eq 0){
                        $result=Get-VerificationResult $false $null ([string]$state.ExpectedInfSha256) '' ''
                    }else{
                        if($device.Count -ne 1){throw 'Windows returned multiple devices for the selected GPU.'}
                        $problem=Get-PnpDeviceProperty -InstanceId ([string]$state.DeviceInstanceId) -KeyName 'DEVPKEY_Device_ProblemCode' -ErrorAction Stop
                        if($null -eq $problem -or $null -eq $problem.Data){throw 'Windows did not provide the GPU device problem code.'}
                        $drivers=@(Get-CimInstance Win32_PnPSignedDriver -ErrorAction Stop|Where-Object{$_.DeviceID -eq [string]$state.DeviceInstanceId})
                        $hash=''
                        $version='unknown'
                        if($drivers.Count -eq 1){
                            $version=[string]$drivers[0].DriverVersion
                            $inf=[string]$drivers[0].InfName
                            if($inf -match '^oem\d+\.inf$'){
                                $infPath=Join-Path (Join-Path $env:WINDIR 'INF') $inf
                                $hash=(Get-FileHash -LiteralPath $infPath -Algorithm SHA256 -ErrorAction Stop).Hash
                            }
                        }
                        $result=Get-VerificationResult $true ([int]$problem.Data) ([string]$state.ExpectedInfSha256) $hash $version
                    }
                }catch{
                    $result=[pscustomobject]@{Title='Could not verify the driver';Detail="The post-restart check could not finish: $($_.Exception.Message)"}
                }
                if($result.Title -eq 'Graphics driver verified' -or $attempt -eq 14){break}
                [Windows.Forms.Application]::DoEvents()
                Start-Sleep -Seconds 2
            }
        }catch{
            $result=[pscustomobject]@{Title='Could not verify the driver';Detail="The post-restart check could not finish: $($_.Exception.Message)"}
        }
        $heading.Text=$result.Title
        $detail.Text=$result.Detail
        $close.Enabled=$true
    })
    [void]$form.ShowDialog()
    try{
        $current=(Get-ItemProperty -LiteralPath $runKey -Name $runName -ErrorAction Stop).$runName
        if(([string]$current).EndsWith((' -File "'+$scriptPath+'"'),[StringComparison]::OrdinalIgnoreCase)){
            Remove-ItemProperty -LiteralPath $runKey -Name $runName -ErrorAction Stop
        }
    }catch{
        [void][Windows.Forms.MessageBox]::Show("Windows could not remove the one-time startup entry: $($_.Exception.Message)",
            'AMD driver verification',[Windows.Forms.MessageBoxButtons]::OK,[Windows.Forms.MessageBoxIcon]::Warning)
    }
}catch{
    [void][Windows.Forms.MessageBox]::Show("The post-restart check could not start: $($_.Exception.Message)`r`n`r`nIt will remain pending for the next sign-in.",
        'AMD driver verification',[Windows.Forms.MessageBoxButtons]::OK,[Windows.Forms.MessageBoxIcon]::Warning)
}finally{
    $mutex.ReleaseMutex()
    $mutex.Dispose()
}

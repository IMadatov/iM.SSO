import { ChangeDetectionStrategy, Component, inject } from '@angular/core'
import { TranslocoPipe } from '@jsverse/transloco'
import { AdminFeedbackService } from 'app/shared/services/admin-feedback.service'
import { saveBlob } from 'app/shared/utils/csv-download'
import { ButtonModule } from 'primeng/button'
import { DynamicDialogConfig, DynamicDialogRef } from 'primeng/dynamicdialog'
import { MessageModule } from 'primeng/message'

export type ClientSecretDialogData = {
  clientId: string
  clientSecret: string
}

@Component({
  selector: 'app-client-secret-dialog',
  imports: [ButtonModule, MessageModule, TranslocoPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './client-secret-dialog.component.html',
})
export class ClientSecretDialogComponent {
  private readonly dialogRef = inject(DynamicDialogRef)
  private readonly config = inject(DynamicDialogConfig<ClientSecretDialogData>)
  private readonly feedback = inject(AdminFeedbackService)

  protected readonly data = this.config.data!

  protected onClose(): void {
    this.dialogRef.close()
  }

  protected async onCopyClientId(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.data.clientId)
      this.feedback.success('admin.system.clients.secretModal.copied')
    } catch {
      this.feedback.error('errors.server')
    }
  }

  protected async onCopy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.data.clientSecret)
      this.feedback.success('admin.system.clients.secretModal.copied')
    } catch {
      this.feedback.error('errors.server')
    }
  }

  protected onDownloadJson(): void {
    const payload = {
      clientId: this.data.clientId,
      clientSecret: this.data.clientSecret,
    }
    const blob = new Blob([`${JSON.stringify(payload, null, 2)}\n`], { type: 'application/json' })
    saveBlob(blob, `${this.safeFileName(this.data.clientId)}.json`)
    this.feedback.success('admin.system.clients.secretModal.downloaded')
  }

  private safeFileName(clientId: string): string {
    const safe = clientId.replace(/[^A-Za-z0-9._-]/g, '_')
    return safe || 'client-credentials'
  }
}

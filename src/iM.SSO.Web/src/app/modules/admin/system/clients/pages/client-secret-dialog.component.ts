import { ChangeDetectionStrategy, Component, inject } from '@angular/core'
import { TranslocoPipe } from '@jsverse/transloco'
import { AdminFeedbackService } from 'app/shared/services/admin-feedback.service'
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
}

import { TestBed } from '@angular/core/testing'
import { provideTransloco, TranslocoLoader } from '@jsverse/transloco'
import { AdminFeedbackService } from 'app/shared/services/admin-feedback.service'
import { DynamicDialogConfig, DynamicDialogRef } from 'primeng/dynamicdialog'
import { of } from 'rxjs'
import { ClientSecretDialogComponent } from './client-secret-dialog.component'

class TestTranslocoLoader implements TranslocoLoader {
  getTranslation() {
    return of({})
  }
}

describe('ClientSecretDialogComponent copy', () => {
  let component: ClientSecretDialogComponent

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ClientSecretDialogComponent],
      providers: [
        provideTransloco({
          config: { availableLangs: ['en'], defaultLang: 'en' },
          loader: TestTranslocoLoader,
        }),
        { provide: DynamicDialogRef, useValue: { close: () => undefined } },
        {
          provide: DynamicDialogConfig,
          useValue: { data: { clientId: 'imssocid-abc', clientSecret: 'imssocs-secret' } },
        },
        { provide: AdminFeedbackService, useValue: { success: () => undefined, error: () => undefined } },
      ],
    }).compileComponents()

    const fixture = TestBed.createComponent(ClientSecretDialogComponent)
    component = fixture.componentInstance
    spyOn(navigator.clipboard, 'writeText').and.resolveTo()
  })

  it('copies the client id', async () => {
    await (component as unknown as { onCopyClientId: () => Promise<void> }).onCopyClientId()
    expect(navigator.clipboard.writeText).toHaveBeenCalledWith('imssocid-abc')
  })

  it('copies the client secret', async () => {
    await (component as unknown as { onCopy: () => Promise<void> }).onCopy()
    expect(navigator.clipboard.writeText).toHaveBeenCalledWith('imssocs-secret')
  })
})

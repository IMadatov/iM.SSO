import { TestBed } from '@angular/core/testing'
import { provideNoopAnimations } from '@angular/platform-browser/animations'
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
  let fixture: ReturnType<typeof TestBed.createComponent<ClientSecretDialogComponent>>

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ClientSecretDialogComponent],
      providers: [
        provideNoopAnimations(),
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

    fixture = TestBed.createComponent(ClientSecretDialogComponent)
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

  it('downloads client id and secret as JSON', async () => {
    let downloaded: Blob | undefined
    let filename = ''
    spyOn(URL, 'createObjectURL').and.callFake((obj: Blob | MediaSource) => {
      downloaded = obj as Blob
      return 'blob:client-credentials'
    })
    spyOn(URL, 'revokeObjectURL')
    spyOn(HTMLAnchorElement.prototype, 'click').and.callFake(function (this: HTMLAnchorElement) {
      filename = this.download
    })

    fixture.detectChanges()
    const buttons = [...fixture.nativeElement.querySelectorAll('button')] as HTMLButtonElement[]
    const download = buttons.find((button) => button.textContent?.includes('downloadJson') || button.querySelector('.pi-download'))
    expect(download).toBeDefined()
    download!.click()

    expect(filename).toBe('imssocid-abc.json')
    expect(downloaded).toBeDefined()
    expect(downloaded!.type).toBe('application/json')
    expect(JSON.parse(await downloaded!.text())).toEqual({
      clientId: 'imssocid-abc',
      clientSecret: 'imssocs-secret',
    })
  })
})

import { signal } from '@angular/core'
import { ComponentFixture, TestBed } from '@angular/core/testing'
import { provideNoopAnimations } from '@angular/platform-browser/animations'
import { provideTransloco } from '@jsverse/transloco'
import { GridService } from './common/grid.service'
import { GridComponent } from './grid.component'

describe('GridComponent', () => {
  let fixture: ComponentFixture<GridComponent<unknown>>
  let gridService: jasmine.SpyObj<GridService<unknown>> & {
    data: ReturnType<typeof signal<unknown[]>>
    isLoading: ReturnType<typeof signal<boolean>>
    totalRecords: ReturnType<typeof signal<number>>
    isArchiveView: ReturnType<typeof signal<boolean>>
    pageEvent: { pageIndex: number; pageSize: number; length: number }
    filterSort: { sortField: string; sortOrder: number; filters: Record<string, unknown> }
  }

  beforeEach(async () => {
    gridService = jasmine.createSpyObj('GridService', ['onLoadPage', 'clearFilters', 'applyFilters'], {
      data: signal<unknown[]>([]),
      isLoading: signal(false),
      totalRecords: signal(0),
      isArchiveView: signal(false),
      pageEvent: { pageIndex: 0, pageSize: 10, length: 0 },
      filterSort: { sortField: '', sortOrder: 1, filters: {} },
    })

    await TestBed.configureTestingModule({
      imports: [GridComponent],
      providers: [
        provideNoopAnimations(),
        provideTransloco({ config: { availableLangs: ['en'], defaultLang: 'en' } }),
      ],
    }).compileComponents()

    fixture = TestBed.createComponent(GridComponent)
    fixture.componentRef.setInput('$data', gridService)
    fixture.componentRef.setInput('columns', [{ field: 'name', header: 'Name' }])
    fixture.componentRef.setInput('title', 'Test')
  })

  it('loads once on init via PrimeNG onLazyLoad (not a second AfterViewInit fetch)', () => {
    fixture.detectChanges()
    // Lazy table emits onLazyLoad once when created. A leftover AfterViewInit fetch would make this 2.
    expect(gridService.onLoadPage).toHaveBeenCalledTimes(1)
  })
})
